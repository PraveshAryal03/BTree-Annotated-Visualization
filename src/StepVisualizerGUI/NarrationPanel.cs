using BTreeStepper;

namespace StepVisualizerGUI
{
  /// <summary>The narrator: what is happening in this step, and why.</summary>
  internal sealed class NarrationPanel : TableLayoutPanel
  {
    private readonly Label _badge = new() { AutoSize = true, ForeColor = Color.White, Padding = new Padding(8, 3, 8, 3) };
    private readonly Label _counter = new() { AutoSize = true, ForeColor = Theme.MutedText, Padding = new Padding(0, 4, 0, 0) };
    private readonly Label _title = WrappingLabel(new Font(Theme.FontFamily, 15, FontStyle.Bold), Theme.Text);
    private readonly Label _detail = WrappingLabel(new Font(Theme.FontFamily, 12), Theme.Text);
    private readonly Label _rules = WrappingLabel(new Font(Theme.FontFamily, 8.5f), Theme.MutedText);
    private readonly Label _signpostSwatch = Swatch(Theme.Signpost, "signpost (copy) ⇢ leaf link");

    public NarrationPanel()
    {
      BackColor = Color.White;
      BorderStyle = BorderStyle.FixedSingle;
      ColumnCount = 1;
      ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      AutoSize = true;
      AutoSizeMode = AutoSizeMode.GrowAndShrink;
      Padding = new Padding(8);
      _badge.Font = new Font(Theme.FontFamily, 9, FontStyle.Bold);

      var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
      header.Controls.Add(_badge);
      header.Controls.Add(_counter);

      var legend = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 2) };
      legend.Controls.Add(Swatch(Theme.Compare, "being compared"));
      legend.Controls.Add(Swatch(Theme.Marked, "just added / moved"));
      legend.Controls.Add(Swatch(ColorTranslator.FromHtml("#dbeafe"), "▼ current node"));
      legend.Controls.Add(Swatch(ColorTranslator.FromHtml("#fee2e2"), "breaks a rule"));
      legend.Controls.Add(_signpostSwatch);

      Controls.Add(header);
      Controls.Add(_title);
      Controls.Add(_detail);
      Controls.Add(legend);
      Controls.Add(_rules);
    }

    private static Label WrappingLabel(Font font, Color color) => new()
    {
      AutoSize = true,
      Anchor = AnchorStyles.Left | AnchorStyles.Right,
      Font = font,
      ForeColor = color,
      UseMnemonic = false,
      Margin = new Padding(0, 3, 0, 3),
    };

    private static Label Swatch(Color color, string text) => new()
    {
      AutoSize = true,
      Text = text,
      BackColor = color,
      ForeColor = Theme.Text,
      Padding = new Padding(6, 2, 6, 2),
      Margin = new Padding(0, 0, 8, 0),
    };

    private string _treeName = "B-tree";

    public void SetRules(Rules rules)
    {
      _treeName = rules.TreeName;
      _rules.Text = rules.Summary();
      _signpostSwatch.Visible = rules.IsBPlus;
    }

    public void ShowStep(Step? step, string counter)
    {
      _counter.Text = counter;
      if (step is null)
      {
        _badge.Visible = false;
        _title.Text = $"Welcome! Let's build a {_treeName} one step at a time.";
        _detail.Text = "Type a number (or several, like 10 20 30) and press Insert. " +
          "Then press Next step ▶ to watch every comparison, move and split.";
        return;
      }
      _badge.Visible = true;
      _badge.Text = Theme.PhaseName(step.Phase);
      _badge.BackColor = Theme.ForPhase(step.Phase);
      _title.Text = step.Title;
      _detail.Text = step.Detail;
    }
  }
}
