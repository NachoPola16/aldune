using System.Security.Cryptography;
using System.Net.Http;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>
/// Las dos mitades de una invitación al servidor de sync (docs/SYNC.md → «Invitations»): quien aloja crea un código de un solo uso con el token
/// de administrador, y quien recibe lo pega para tener su propio espacio. La red y las reglas están en Core (<see cref="SyncInviteClient"/>,
/// <see cref="SyncService.JoinWithInvitation"/>); esto solo es la ventana.
/// </summary>
internal partial class InviteWindow : Window
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
    private readonly bool _owner;
    private readonly string _serverUrl;
    private readonly Action<string, string, SyncShareCodeData?>? _join;
    private readonly Func<string, string, string, Task<InviteResult?>>? _create;
    private readonly SyncService? _sync;
    private bool _busy;
    private bool _created;

    // Joining a shared space takes two pieces that reach the person by different channels: the invitation link (no key in it) and the key
    // code. They can be pasted in either order; the first one is kept until the other arrives.
    private (string Url, string Code, string? Check)? _pendingInvitation;
    private SyncShareCodeData? _pendingKey;

    /// <summary>Qué se pidió al cerrar: el perfil nuevo en el modo «unirse» (para que la ventana de ajustes lo recargue).</summary>
    public bool Joined { get; private set; }

    private InviteWindow(bool owner, string serverUrl, Action<string, string, SyncShareCodeData?>? join,
        Func<string, string, string, Task<InviteResult?>>? create = null, bool createSpace = false, string? initialLink = null,
        SyncService? sync = null)
    {
        InitializeComponent();
        ThemeManager.ScaleWindowToText(this);
        NativeMethods.CloakUntilFirstFrame(this);
        _owner = owner;
        _serverUrl = serverUrl;
        _join = join;
        _create = create;
        _sync = sync;
        Closing += (_, args) => args.Cancel = _busy && !Joined;
        // The key of a half-joined space must not outlive the window.
        Closed += (_, _) => ForgetPendingKey();
        CloseButton.Content = Strings.DialogCancel;

        if (owner)
        {
            Title = TitleText.Text = Strings.InviteCreateTitle;
            HintText.Text = Strings.InviteCreateHint;
            FirstLabel.Text = Strings.InviteAdminTokenLabel;
            FirstInput.Visibility = Visibility.Collapsed;
            AdminInput.Visibility = Visibility.Visible;
            SecondLabel.Text = Strings.InviteLabelLabel;
            LabelPanel.Visibility = Visibility.Visible;
            ActionButton.Content = Strings.InviteCreateAction;
            if (createSpace)
            {
                Title = TitleText.Text = Strings.SharedSpaceCreate;
                HintText.Text = Strings.SharedSpaceCreateHint;
                SecondLabel.Text = Strings.SharedSpaceName;
                ServerPanel.Visibility = Visibility.Visible;
                ServerInput.Text = serverUrl;
            }
        }
        else
        {
            Title = TitleText.Text = Strings.InviteJoinTitle;
            HintText.Text = Strings.SharedSpaceJoinHint;
            FirstLabel.Text = Strings.InviteJoinLabel;
            FirstInput.Text = initialLink ?? string.Empty;
            ActionButton.Content = Strings.InviteJoinAction;
        }

        Loaded += (_, _) =>
        {
            NativeMethods.ForceActivate(this);
            if (owner) AdminInput.Focus(); else FirstInput.Focus();
        };
    }

    /// <summary>
    /// Quien recibe: pega la invitación (y, para un espacio compartido, el código de clave que le llegó aparte). <paramref name="join"/> recibe
    /// (dirección, token) y crea el perfil; <paramref name="sync"/> sirve para comprobar el espacio antes de canjear nada.
    /// </summary>
    public static bool ShowJoin(Window owner, SyncService sync, Action<string, string, SyncShareCodeData?> join, string? link = null)
    {
        var window = Create(owner, new InviteWindow(false, string.Empty, join, initialLink: link, sync: sync));
        window.ShowDialog();
        return window.Joined;
    }

    /// <summary>Quien aloja: crea una invitación para <paramref name="serverUrl"/> (la del perfil activo).</summary>
    public static void ShowCreate(Window owner, string serverUrl) =>
        Create(owner, new InviteWindow(true, serverUrl, null)).ShowDialog();

    public static bool ShowCreateSpace(Window owner, string serverUrl, SyncService sync)
    {
        var window = Create(owner, new InviteWindow(true, serverUrl, null, async (server, admin, name) =>
        {
            name = name.Trim();
            if (name.Length == 0) throw new InviteException(InviteFailure.InvalidCode);
            var invitation = await SyncInviteClient.CreateAsync(Http, server, admin, name);
            if (!SyncInvite.TryParse(invitation, out _, out var code)) throw new InviteException(InviteFailure.Server);
            var (token, space) = await SyncInviteClient.RedeemWithSpaceAsync(Http, server, code);
            if (!SyncInvite.IsRegisteredSpace(space)) throw new InviteException(InviteFailure.NotSupported);
            sync.JoinWithInvitation(name, server, token, $"space-{space}");
            return (InviteResult?)null;
        }, createSpace: true));
        window.ShowDialog();
        return window.Joined;
    }

    public static void ShowShareSpace(Window owner, string serverUrl, string memberToken, string profileCode) =>
        Create(owner, new InviteWindow(true, serverUrl, null, async (server, admin, label) =>
        {
            var share = SyncShareCodeCodec.Decode(profileCode);
            try
            {
                var space = await SyncInviteClient.GetRegisteredSpaceAsync(Http, server, memberToken);
                if (!string.Equals(share.Tag, $"space-{space}", StringComparison.OrdinalIgnoreCase))
                    throw new InviteException(InviteFailure.NotSupported);
                if (!await CanReadSpace(server, memberToken, $"space-{space}", share.Key))
                    throw new InviteException(InviteFailure.SpaceUnreadable);
                var invite = await SyncInviteClient.CreateSpaceInviteAsync(Http, server, space, admin, label);
                // Two pieces for two channels: the link carries only the invitation and a check of the key, never the key itself.
                var link = JoinLink.Build(null, invite, server, check: SpaceKeyCheck.Compute(share.Key, share.Tag!));
                return new InviteResult(link, profileCode);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(share.Key);
            }
        })).ShowDialog();

    private static InviteWindow Create(Window owner, InviteWindow window)
    {
        if (owner is { IsLoaded: true })
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return window;
    }

    private async void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        // Tras crear la invitación, el botón principal copia el texto.
        if (_created)
        {
            // The clipboard can be locked by another program (COMException); that must not reach the global crash notice.
            try
            {
                SecretClipboard.SetText(ResultBox.Text);
                ShowStatus(Strings.InviteCopied, error: false);
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // Nothing to report: the text stays selected in the box for copying by hand.
                ResultBox.SelectAll();
                ResultBox.Focus();
            }
            return;
        }

        _busy = true;
        ActionButton.IsEnabled = false;
        StatusText.Visibility = Visibility.Collapsed;
        try
        {
            if (_owner) await CreateInvitation(); else await JoinServer();
        }
        catch (InviteException ex)
        {
            ShowStatus(Message(ex.Failure), error: true);
        }
        catch (FormatException) when (!_owner)
        {
            ShowStatus(Strings.InviteErrPaste, error: true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ShowStatus(Strings.InviteErrServer, error: true);
        }
        finally
        {
            _busy = false;
            ActionButton.IsEnabled = true;
        }
    }

    private async Task CreateInvitation()
    {
        var server = ServerPanel.Visibility == Visibility.Visible ? ServerInput.Text.Trim() : _serverUrl;
        if (_create is not null && !IsSharedSpaceServer(server))
        {
            ShowStatus(Strings.SharedSpaceServer, error: true);
            return;
        }
        if (string.IsNullOrWhiteSpace(server) || AdminInput.Password.Trim().Length == 0)
        {
            ShowStatus(Strings.InviteErrNeedAdmin, error: true);
            return;
        }

        if (!ConfirmCleartext(server)) return;
        string text;
        string? keyCode = null;
        if (_create is null)
        {
            text = await SyncInviteClient.CreateAsync(Http, server, AdminInput.Password, LabelInput.Text);
        }
        else
        {
            var result = await _create(server, AdminInput.Password, LabelInput.Text);
            if (result is null)
            {
                Joined = true;
                Close();
                return;
            }
            (text, keyCode) = (result.Link, result.KeyCode);
        }
        ResultBox.Text = text;
        ResultPanel.Visibility = Visibility.Visible;
        FirstLabel.Visibility = AdminInput.Visibility = LabelPanel.Visibility = Visibility.Collapsed;
        HintText.Text = _create is null ? Strings.InviteCreatedHint : Strings.SharedSpaceLinkHint;
        if (_create is not null) QrButton.Visibility = Visibility.Visible;
        if (keyCode is not null)
        {
            // The key code is shown apart, with its own copy and QR, so each piece can be sent by a different channel.
            ResultLabel.Text = Strings.SharedSpaceInviteLinkLabel;
            ResultLabel.Visibility = Visibility.Visible;
            KeyBox.Text = keyCode;
            KeyPanel.Visibility = Visibility.Visible;
        }
        ActionButton.Content = Strings.Copy;
        CloseButton.Content = Strings.DialogOk;
        _created = true;
        AdminInput.Clear();
    }

    /// <summary>
    /// Reads what was pasted (an invitation link, a key code, or an old link with both) and keeps each piece until the other arrives. A
    /// plain invitation, with no check of a key, needs nothing else. Nothing touches the server until the key is known to belong to the
    /// invitation: the one-use code is spent only when the two pieces agree.
    /// </summary>
    private async Task JoinServer()
    {
        var text = FirstInput.Text;
        var link = JoinLink.Find(text);
        if (link?.Invitation is not null)
        {
            if (!SyncInvite.TryParse(link.Invitation, out var linkUrl, out var linkCode))
            {
                ShowStatus(Strings.InviteErrPaste, error: true);
                return;
            }
            _pendingInvitation = (linkUrl, linkCode, link.Check);
        }
        else if (link is null && SyncInvite.TryParse(text, out var plainUrl, out var plainCode))
        {
            _pendingInvitation = (plainUrl, plainCode, null);
        }

        var keyText = link?.ProfileCode ?? (SyncShareCodeCodec.IsShareCode(text.Trim()) ? text.Trim() : null);
        if (keyText is not null)
        {
            ForgetPendingKey();
            _pendingKey = SyncShareCodeCodec.Decode(keyText);
        }

        if (_pendingInvitation is null && _pendingKey is null)
        {
            ShowStatus(Strings.InviteErrPaste, error: true);
            return;
        }

        // A key without an invitation, or an invitation that announces a key (its check) without one: ask for the missing piece.
        if (_pendingInvitation is null)
        {
            AskForTheOtherPiece(Strings.SharedSpaceNeedLink);
            return;
        }
        if (_pendingKey is null && _pendingInvitation.Value.Check is not null)
        {
            AskForTheOtherPiece(Strings.SharedSpaceNeedKeyCode);
            return;
        }

        var (url, code, check) = _pendingInvitation.Value;
        var share = _pendingKey;
        try
        {
            if (share is not null)
            {
                if (share.Scope != SyncScopeKind.Tag || !SyncInvite.IsSharedSpaceTag(share.Tag) || !SyncInvite.IsCleanOrigin(url) ||
                    share.Transport != SyncTransportKind.Server || !SameServer(share.ServerUrl, url))
                {
                    ForgetPendingKey();
                    ShowStatus(Strings.InviteErrPaste, error: true);
                    return;
                }
                // Before anything is spent or asked of the server: the key code must be the one of this invitation. A link without the check is
                // refused as well: an empty space cannot prove the key later, so a forged link would only have to leave the check out.
                if (check is null || !SpaceKeyCheck.Matches(share.Key, share.Tag, check))
                {
                    ForgetPendingKey();
                    ShowStatus(Strings.SharedSpaceKeyMismatch, error: true);
                    return;
                }
                if (_sync?.HoldsSpaceOnAnotherServer(share.Tag!, url) == true)
                {
                    ShowStatus(Strings.SharedSpaceOtherServer, error: true);
                    return;
                }
                if (AppDialog.Show(this, Strings.SharedSpaceJoinConfirm(share.ProfileName ?? share.Tag!, share.Tag!, url),
                        Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                // The notes this device already has for the space go to that server: say so, naming it, when they exist.
                if (_sync?.CountNotesOfSpace(share.Tag!) is > 0 and var count &&
                    AppDialog.Show(this, Strings.SharedSpaceUploadConfirm(count, new Uri(url).Authority),
                        Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            }

            if (!ConfirmCleartext(url)) return;
            var (token, space) = await SyncInviteClient.RedeemWithSpaceAsync(Http, url, code);
            try
            {
                if (share is { Tag: { } tag } && (!SyncInvite.IsRegisteredSpace(space) ||
                    !string.Equals(tag, $"space-{space}", StringComparison.OrdinalIgnoreCase) ||
                    !await CanReadSpace(url, token, tag, share.Key)))
                    throw new InviteException(InviteFailure.SpaceUnreadable);
                _join!(url, token, share);
            }
            catch
            {
                // The invitation is spent, but the person must not stay as a member nobody can see.
                await LeaveQuietly(url, token);
                throw;
            }
            Joined = true;
            Close();
        }
        finally
        {
            if (Joined) ForgetPendingKey();
        }
    }

    private void AskForTheOtherPiece(string message)
    {
        FirstInput.Clear();
        FirstInput.Focus();
        ShowStatus(message, error: false);
    }

    private void ForgetPendingKey()
    {
        if (_pendingKey is not null) CryptographicOperations.ZeroMemory(_pendingKey.Key);
        _pendingKey = null;
    }

    private static async Task LeaveQuietly(string url, string token)
    {
        try
        {
            await SyncInviteClient.LeaveSpaceAsync(Http, url, token);
        }
        catch (InviteException)
        {
            // A clean-up that fails must not hide the reason the join failed.
        }
    }

    internal static bool IsSharedSpaceServer(string url) => SyncInvite.IsCleanOrigin(url);

    private static async Task<bool> CanReadSpace(string url, string token, string tag, byte[] key)
    {
        using var transport = new HttpSyncTransport(url, token);
        return await Task.Run(() => SyncService.CanReadSharedSpace(transport, tag, key));
    }

    private static bool SameServer(string? profileUrl, string inviteUrl) =>
        Uri.TryCreate(profileUrl?.TrimEnd('/'), UriKind.Absolute, out var profile) &&
        Uri.TryCreate(inviteUrl.TrimEnd('/'), UriKind.Absolute, out var invite) &&
        string.Equals(profile.AbsoluteUri, invite.AbsoluteUri, StringComparison.Ordinal);

    private void OnQrClick(object sender, RoutedEventArgs e)
    {
        var qr = ShareQr.BuildJoinLink(ResultBox.Text);
        if (qr.TooLarge)
        {
            ShowStatus(Strings.QrTooLargeStatus, error: true);
            return;
        }
        new ShareQrWindow(this, qr, sharedSpace: true).ShowDialog();
    }

    private void OnCopyKeyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            SecretClipboard.SetText(KeyBox.Text);
            ShowStatus(Strings.InviteCopied, error: false);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // The clipboard is locked by another program: the code stays selected in the box for copying by hand.
            KeyBox.SelectAll();
            KeyBox.Focus();
        }
    }

    private void OnKeyQrClick(object sender, RoutedEventArgs e)
    {
        var qr = ShareQr.Build(KeyBox.Text);
        if (qr.TooLarge)
        {
            ShowStatus(Strings.QrTooLargeStatus, error: true);
            return;
        }
        new ShareQrWindow(this, qr).ShowDialog();
    }

    /// <summary>The admin token and the one-use code travel with these calls: over plain http outside the home network the person must say so explicitly.</summary>
    private bool ConfirmCleartext(string url)
    {
        if (!CleartextUrl.IsOutsideLan(url)) return true;
        return AppDialog.Show(this, Strings.SyncInsecureUrlWarning + "\n\n" + Strings.SyncInsecureContinue, Title,
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private void ShowStatus(string text, bool error)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, error ? "AlduneErrorTextBrush" : "AlduneMutedTextBrush");
        StatusText.Visibility = Visibility.Visible;
    }

    private static string Message(InviteFailure failure) => failure switch
    {
        InviteFailure.InvalidCode => Strings.InviteErrInvalid,
        InviteFailure.SpaceUnreadable => Strings.SharedSpaceCannotRead,
        InviteFailure.Offline => Strings.InviteErrOffline,
        InviteFailure.NotAllowed => Strings.InviteErrNotAllowed,
        InviteFailure.NotSupported => Strings.InviteErrNotSupported,
        InviteFailure.ServerFull => Strings.InviteErrFull,
        InviteFailure.TooManyAttempts => Strings.InviteErrBusy,
        _ => Strings.InviteErrServer,
    };

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        NativeMethods.ApplyRoundedCorners(new WindowInteropHelper(this).Handle);
        NativeMethods.SetFrameColor(this, (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(ThemeManager.Color("Ground")));
    }
}

/// <summary>What inviting someone to a shared space produces: the link (an invitation and a check of the key, no key) and, apart, the key code.</summary>
internal sealed record InviteResult(string Link, string? KeyCode);
