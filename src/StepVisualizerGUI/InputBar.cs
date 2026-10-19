using BTreeStepper;

namespace StepVisualizerGUI
{
  /// <summary>
  /// The two rows at the top of the window:
  /// tree settings (type, order, clear) and operations (value and range).
  /// </summary>
  internal sealed class InputBar : TableLayoutPanel
  {
    private readonly ComboBox _typeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95 };
    private readonly ComboBox _orderBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 50 };
    private readonly Label _hint = Text_("");
    private readonly Label _error = Text_("");
    private readonly TextBox _valueBox = new() { Width = 170, PlaceholderText = "e.g. 50  or  10 20 30" };
    private readonly TextBox _fromBox = new() { Width = 55, PlaceholderText = "from" };
    private readonly TextBox _toBox = new() { Width = 55, PlaceholderText = "to" };
    private Rules _rules;
    private bool _showingRules;

    /// <summary>Operation kind ("insert", "delete", "search") and the typed text.</summary>
    public event Action<string, string>? OperationRequested;
    /// <summary>Range kind ("search range", "delete range"), from text, to text.</summary>
    public event Action<string, string, string>? RangeRequested;
    /// <summary>The learner picked a new tree type or order.</summary>
    public event Action<Rules>? RulesRequested;
    public event Action? ClearRequested;

    public InputBar(Rules rules)
    {
      _rules = rules;
      Dock = DockStyle.Fill;
      AutoSize = true;
      ColumnCount = 1;
      ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      _typeBox.Items.AddRange(new object[] { "B-Tree", "B+Tree" });
      for (int order = Rules.MinOrder; order <= Rules.MaxOrder; order++)
        _orderBox.Items.Add(order);
      ShowRules(rules);
      _error.ForeColor = Theme.ErrorText;
      _hint.ForeColor = Theme.MutedText;

      var settings = Row(Text_("Tree type:"), _typeBox, Text_("Order:"), _orderBox, _hint,
        Button_("Clear tree", () => ClearRequested?.Invoke()));
      var operations = Row(Text_("Value:"), _valueBox,
        Button_("Insert", () => Request("insert")),
        Button_("Delete", () => Request("delete")),
        Button_("Search", () => Request("search")),
        new Panel { Width = 18, Height = 1 },
        Text_("Range:"), _fromBox, Text_("to"), _toBox,
        Button_("Search range", () => RequestRange("search range")),
        Button_("Delete range", () => RequestRange("delete range")),
        _error);
      Controls.Add(settings);
      Controls.Add(operations);

      _valueBox.KeyDown += (_, e) =>
      {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        Request("insert");
      };
      _typeBox.SelectedIndexChanged += (_, _) => RequestRules();
      _orderBox.SelectedIndexChanged += (_, _) => RequestRules();
    }

    /// <summary>Show these rules without raising <see cref="RulesRequested"/>.</summary>
    public void ShowRules(Rules rules)
    {
      _rules = rules;
      _showingRules = true;
      try
      {
        _typeBox.SelectedIndex = rules.IsBPlus ? 1 : 0;
        _orderBox.SelectedItem = rules.Order;
      }
      finally
      {
        _showingRules = false;
      }
      _hint.Text = $"(max {rules.MaxKeys} keys per node" +
        (rules.IsBPlus ? "; all keys live in the linked leaves)" : ")");
    }

    public void ShowError(string message) => _error.Text = message;

    public void ClearInputs()
    {
      _error.Text = "";
      _valueBox.Clear();
      _fromBox.Clear();
      _toBox.Clear();
    }

    private void Request(string kind) => OperationRequested?.Invoke(kind, _valueBox.Text);

    private void RequestRange(string kind) =>
      RangeRequested?.Invoke(kind, _fromBox.Text, _toBox.Text);

    private void RequestRules()
    {
      if (_showingRules || _typeBox.SelectedIndex < 0 || _orderBox.SelectedItem is not int order)
        return;
      var kind = _typeBox.SelectedIndex == 1 ? TreeKind.BPlusTree : TreeKind.BTree;
      if (kind != _rules.Kind || order != _rules.Order)
        RulesRequested?.Invoke(new Rules(order, kind));
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
      var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
      row.Controls.AddRange(controls);
      return row;
    }

    private static Label Text_(string text) =>
      new() { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 3) };

    private static Button Button_(string text, Action onClick)
    {
      var button = new Button { Text = text, AutoSize = true };
      button.Click += (_, _) => onClick();
      return button;
    }
  }
}
