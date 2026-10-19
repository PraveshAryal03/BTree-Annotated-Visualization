using BTreeStepper;

namespace StepVisualizerGUI
{
  /// <summary>Colors and fonts used by the visualizer, in one place.</summary>
  internal static class Theme
  {
    public static readonly Color Background = ColorTranslator.FromHtml("#f7f8fa");
    public static readonly Color Window = ColorTranslator.FromHtml("#f0f0f0");
    public static readonly Color NodeFill = Color.White;
    public static readonly Color NodeBorder = ColorTranslator.FromHtml("#8a94a6");
    public static readonly Color Text = ColorTranslator.FromHtml("#1f2733");
    public static readonly Color MutedText = ColorTranslator.FromHtml("#5b6575");
    public static readonly Color Edge = ColorTranslator.FromHtml("#a3abb9");

    public static readonly Color Focus = ColorTranslator.FromHtml("#2563eb");   // current node, arrow
    public static readonly Color Compare = ColorTranslator.FromHtml("#fbbf24"); // key being compared
    public static readonly Color Marked = ColorTranslator.FromHtml("#86efac");  // key just added/moved
    public static readonly Color Warn = ColorTranslator.FromHtml("#dc2626");    // node breaking a rule
    public static readonly Color ErrorText = ColorTranslator.FromHtml("#b91c1c");
    public static readonly Color Signpost = ColorTranslator.FromHtml("#e8edf7"); // B+ internal keys
    public static readonly Color LeafLink = ColorTranslator.FromHtml("#7c8aa5");

    public const string FontFamily = "Segoe UI";

    private static readonly Dictionary<Phase, string> PhaseColors = new()
    {
      [Phase.Start] = "#64748b",
      [Phase.Compare] = "#b45309",
      [Phase.MoveDown] = "#2563eb",
      [Phase.Insert] = "#15803d",
      [Phase.Split] = "#dc2626",
      [Phase.Remove] = "#9333ea",
      [Phase.Borrow] = "#0e7490",
      [Phase.Merge] = "#c2410c",
      [Phase.Check] = "#475569",
      [Phase.Found] = "#15803d",
      [Phase.NotFound] = "#b91c1c",
      [Phase.Done] = "#15803d",
      [Phase.FollowLink] = "#0e7490",
    };

    public static Color ForPhase(Phase phase) => ColorTranslator.FromHtml(PhaseColors[phase]);

    public static string PhaseName(Phase phase) => phase switch
    {
      Phase.MoveDown => "MOVE DOWN",
      Phase.NotFound => "NOT FOUND",
      Phase.FollowLink => "FOLLOW LINK",
      _ => phase.ToString().ToUpperInvariant(),
    };
  }
}
