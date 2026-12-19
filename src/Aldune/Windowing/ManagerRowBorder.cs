using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace Aldune.Windowing;

/// <summary>
/// A row of Manage notes. The list keeps its own interaction model (a click opens the note, the box selects), so it is not a ListView; this border
/// only tells assistive technology what the row is: a list item with a selected state that Narrator announces and can change.
/// </summary>
public sealed class ManagerRowBorder : Border
{
    private NoteRow? _row;

    public ManagerRowBorder() => DataContextChanged += (_, _) => Watch(DataContext as NoteRow);

    private void Watch(NoteRow? row)
    {
        if (_row is not null) _row.PropertyChanged -= OnRowChanged;
        _row = row;
        if (_row is not null) _row.PropertyChanged += OnRowChanged;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NoteRow.IsSelected) || sender is not NoteRow row) return;
        (UIElementAutomationPeer.FromElement(this) as ManagerRowPeer)?.RaiseSelected(row.IsSelected);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ManagerRowPeer(this);

    private sealed class ManagerRowPeer(ManagerRowBorder owner) : FrameworkElementAutomationPeer(owner), ISelectionItemProvider
    {
        private NoteRow? Row => owner.DataContext as NoteRow;

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
        protected override string GetClassNameCore() => nameof(ManagerRowBorder);
        protected override bool IsContentElementCore() => true;
        protected override bool IsControlElementCore() => true;

        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.SelectionItem ? this : base.GetPattern(patternInterface);

        public bool IsSelected => Row?.IsSelected == true;
        public IRawElementProviderSimple? SelectionContainer => null;

        public void Select() { if (Row is { } row) row.IsSelected = true; }
        public void AddToSelection() => Select();
        public void RemoveFromSelection() { if (Row is { } row) row.IsSelected = false; }

        public void RaiseSelected(bool selected) =>
            RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !selected, selected);
    }
}
