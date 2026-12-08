using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>
/// What a note does with its done tasks, in one place: as in my settings / stay in place / move to the bottom / delete after a delay of its own.
/// The last one is policy 3 (<see cref="CompletedTasksPolicy.DeleteAfterDelay"/>): it travels with the note and acts on every device that has it, so choosing it
/// always says so and where to get the tasks back. The delay is hours, days or weeks, one hour at least (<see cref="CompletedTasksPolicyRules.NoteDelayMinutes"/>).
/// </summary>
internal partial class DoneTasksRuleWindow : Window
{
    private TaskDelayUnit _unit;
    private int _minutes;

    private DoneTasksRuleWindow(CompletedTasksPolicy policy, int delayMinutes, AppSettings? settings)
    {
        InitializeComponent();
        DefaultSummary.Text = Strings.DoneTasksDeviceSummary(settings);
        // With «Text size» at 130 or 150 % the window grows with it (see ThemeManager.ScaleWindowToText).
        ThemeManager.ScaleWindowToText(this);
        NativeMethods.CloakUntilFirstFrame(this);

        var (resolved, minutes) = CompletedTasksPolicyRules.Resolve(policy, delayMinutes);
        // A note with no delay of its own starts at one day, a sensible value for a shared list.
        var (value, unit) = CompletedTasksPolicyRules.SplitNoteDelay(minutes >= CompletedTasksPolicyRules.MinNoteDelayMinutes ? minutes : 24 * 60);
        _unit = unit;
        _minutes = CompletedTasksPolicyRules.NoteDelayMinutes(value, unit);
        AddUnitRadio(TaskDelayUnit.Hours, Strings.TaskDelayHoursUnit);
        AddUnitRadio(TaskDelayUnit.Days, Strings.TaskDelayDaysUnit);
        AddUnitRadio(TaskDelayUnit.Weeks, Strings.TaskDelayWeeksUnit);
        DelayValueBox.Text = value.ToString();

        (resolved switch
        {
            CompletedTasksPolicy.KeepInPlace => KeepRadio,
            CompletedTasksPolicy.MoveToEnd => EndRadio,
            CompletedTasksPolicy.DeleteAfterDelay => DeleteRadio,
            _ => DefaultRadio
        }).IsChecked = true;
        UpdateDelayPanel();

        Loaded += (_, _) =>
        {
            // The owner is usually the dock (WS_EX_NOACTIVATE): without forcing the foreground, what is typed would go to the application in front.
            NativeMethods.ForceActivate(this);
            (DeleteRadio.IsChecked == true ? DelayValueBox : (IInputElement)(DefaultRadio.IsChecked == true ? DefaultRadio : KeepRadio.IsChecked == true ? KeepRadio : EndRadio)).Focus();
        };
    }

    /// <summary>The choice and delay after Save; null if the window was closed or cancelled. Only set by <see cref="OnSaveClick"/>.</summary>
    internal (CompletedTasksPolicy Policy, int Minutes)? Result { get; private set; }

    /// <summary>Opens the dialog over <paramref name="owner"/>; returns the new rule, or null if it was cancelled.</summary>
    public static (CompletedTasksPolicy Policy, int Minutes)? Show(Window owner, CompletedTasksPolicy policy, int delayMinutes, AppSettings? settings)
    {
        var dialog = new DoneTasksRuleWindow(policy, delayMinutes, settings) { Owner = owner };
        dialog.ShowDialog();
        return dialog.Result;
    }

    private void AddUnitRadio(TaskDelayUnit unit, string label)
    {
        var radio = new RadioButton { GroupName = "DoneRuleUnit", Style = (Style)FindResource("UnitToggleStyle"), Tag = unit, Content = label, IsChecked = _unit == unit };
        radio.Checked += OnUnitChanged;
        UnitContainer.Children.Add(radio);
    }

    private void OnChoiceChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && DelayPanel is null) return;
        UpdateDelayPanel();
    }

    private void UpdateDelayPanel()
    {
        bool deleting = DeleteRadio.IsChecked == true;
        DelayPanel.Visibility = deleting ? Visibility.Visible : Visibility.Collapsed;
        if (deleting) NoticeText.Text = Strings.DoneRuleNotice(_minutes);
    }

    private void OnUnitChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { IsChecked: true, Tag: TaskDelayUnit unit }) return;
        _unit = unit;
        RecomputeMinutes();
    }

    private void OnDelayPreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsDigit);

    // While the number is not valid (empty box half way through deleting, or «0») the last good delay stays: nothing is forced into the box mid-typing.
    private void OnDelayChanged(object sender, TextChangedEventArgs e) => RecomputeMinutes();

    private void RecomputeMinutes()
    {
        if (DelayValueBox is null || NoticeText is null) return;
        if (int.TryParse(DelayValueBox.Text, out var value) && value >= 1) _minutes = CompletedTasksPolicyRules.NoteDelayMinutes(value, _unit);
        if (DeleteRadio.IsChecked == true) NoticeText.Text = Strings.DoneRuleNotice(_minutes);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Result = DeleteRadio.IsChecked == true ? (CompletedTasksPolicy.DeleteAfterDelay, _minutes)
            : EndRadio.IsChecked == true ? (CompletedTasksPolicy.MoveToEnd, 0)
            : KeepRadio.IsChecked == true ? (CompletedTasksPolicy.KeepInPlace, 0)
            : (CompletedTasksPolicy.Default, 0);
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
