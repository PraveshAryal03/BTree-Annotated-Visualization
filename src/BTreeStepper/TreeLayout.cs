namespace BTreeStepper
{
  /// <summary>Screen box for one node. The arrow, highlights and edges are all
  /// drawn from these boxes, which keeps the arrow on the node being worked on.</summary>
  public sealed record NodeBox(float X, float Y, float Width, IReadOnlyList<int> Keys)
  {
    public float CenterX => X + Width / 2;
    public float Bottom => Y + TreeLayout.CellHeight;
    public float CellX(int index) => X + index * TreeLayout.CellWidth;
    public float PointerX(int childIndex) =>
      Keys.Count == 0 ? CenterX : X + childIndex * TreeLayout.CellWidth;
  }

  /// <summary>Where each node goes on screen. Pure math, so it is testable.</summary>
  public static class TreeLayout
  {
    public const float CellWidth = 46;
    public const float CellHeight = 38;
    public const float SiblingGap = 28;
    public const float LevelGap = 90;

    public static float NodeWidth(StepNode node) => Math.Max(1, node.Keys.Length) * CellWidth;

    public static Dictionary<NodePath, NodeBox> Compute(StepNode? root)
    {
      var boxes = new Dictionary<NodePath, NodeBox>();
      if (root is not null)
        Place(root, NodePath.Root, 0, boxes);
      return boxes;
    }

    private static float SubtreeWidth(StepNode node)
    {
      float own = NodeWidth(node);
      if (node.IsLeaf) return own;
      float kids = node.Children.Sum(SubtreeWidth) + SiblingGap * (node.Children.Length - 1);
      return Math.Max(own, kids);
    }

    private static void Place(StepNode node, NodePath path, float left,
      Dictionary<NodePath, NodeBox> boxes)
    {
      float total = SubtreeWidth(node);
      float own = NodeWidth(node);
      float center;
      if (node.IsLeaf)
      {
        center = left + total / 2;
      }
      else
      {
        float[] widths = node.Children.Select(SubtreeWidth).ToArray();
        float cursor = left + (total - widths.Sum() - SiblingGap * (widths.Length - 1)) / 2;
        for (int i = 0; i < widths.Length; i++)
        {
          Place(node.Children[i], path.Child(i), cursor, boxes);
          cursor += widths[i] + SiblingGap;
        }
        center = (boxes[path.Child(0)].CenterX + boxes[path.Child(widths.Length - 1)].CenterX) / 2;
      }
      boxes[path] = new NodeBox(center - own / 2, path.Depth * (CellHeight + LevelGap), own,
        node.Keys);
    }
  }
}
