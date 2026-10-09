namespace B_TreeVisualizationGUI
{
  /// <summary>
  /// One recorded step of an operation: a frozen copy of the tree as it was
  /// drawn, plus the text shown alongside it.
  /// </summary>
  internal sealed record StepSnapshot(
    Dictionary<long, GUINode> Nodes,
    string Narration,
    string CurrentProcess,
    int StepNumber);

  /// <summary>
  /// The steps of the current operation, so the user can go back with
  /// Previous and Restart. Each entry matches one step of the description
  /// header's counter ("Step 4 of 11"), so the two always agree.
  /// </summary>
  /// <remarks>
  /// Snapshots hold cloned nodes, never the live ones: the live
  /// <c>nodeDictionary</c> keeps changing as the engine reports, and other
  /// fields in <see cref="Form1"/> (e.g. <c>oldRoot</c>) hold references into
  /// it, so the live tree is never swapped out to show history.
  /// </remarks>
  internal sealed class StepHistory
  {
    private readonly List<StepSnapshot> _steps = new();

    /// <summary>Index of the step on screen, or -1 when nothing is recorded.</summary>
    public int Index { get; private set; } = -1;

    public int Count => _steps.Count;

    /// <summary>True while an earlier step is shown instead of the latest one.</summary>
    public bool IsBrowsing => Index >= 0 && Index < _steps.Count - 1;

    public StepSnapshot Current => _steps[Index];

    public void Clear()
    {
      _steps.Clear();
      Index = -1;
    }

    /// <summary>
    /// Records the latest state. A message that doesn't start a new step
    /// (e.g. a re-parenting during a split) updates the last entry instead,
    /// so stepping back never shows the same step twice.
    /// </summary>
    public void Record(StepSnapshot snapshot, bool isNewStep)
    {
      if (isNewStep || _steps.Count == 0)
        _steps.Add(snapshot);
      else
        _steps[^1] = snapshot;
      Index = _steps.Count - 1;
    }

    /// <summary>Moves to step <paramref name="index"/>; returns false if out of range.</summary>
    public bool MoveTo(int index)
    {
      if (index < 0 || index >= _steps.Count) return false;
      Index = index;
      return true;
    }

    /// <summary>Deep-copies the node graph, keeping parent/child links between the copies.</summary>
    public static Dictionary<long, GUINode> CloneNodes(Dictionary<long, GUINode> live)
    {
      var clones = new Dictionary<long, GUINode>(live.Count);
      foreach (var node in live.Values)
        CloneNode(node, clones);
      return clones;
    }

    private static GUINode CloneNode(GUINode node, Dictionary<long, GUINode> clones)
    {
      if (clones.TryGetValue(node.ID, out GUINode? existing))
        return existing;

      int[] keys = node.Keys == null ? Array.Empty<int>() : (int[])node.Keys.Clone();
      var copy = new GUINode(node.ID, keys, node.IsLeaf, node.IsRoot, node.height, node.NumKeys)
      {
        NodeWidth = node.NodeWidth,
        NodeHeight = node.NodeHeight,
        Searched = node.Searched,
        nodeHighlighted = node.nodeHighlighted,
        lineHighlighted = node.lineHighlighted,
        leafLinkHighlighted = node.leafLinkHighlighted
      };
      clones[node.ID] = copy; // register before recursing so shared children are copied once

      if (node.Children != null)
        copy.Children = node.Children.Select(child => CloneNode(child, clones)).ToList();
      return copy;
    }
  }
}
