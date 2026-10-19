using System.Collections.Immutable;

namespace BTreeStepper
{
  /// <summary>
  /// Range search: find every key from <c>low</c> to <c>high</c>.
  /// A B+ tree walks down once, then slides along the linked leaves.
  /// A B-tree visits only the subtrees that can hold keys in the range.
  /// </summary>
  public static partial class StepAlgorithms
  {
    public static Operation RangeSearch(StepNode? root, int low, int high, Rules rules)
    {
      if (low > high)
        throw new ArgumentException("The start of a range must not be larger than its end.");
      var rec = new Recorder();
      var found = new List<int>();
      if (root is null)
        rec.Add(new Step(null, Phase.NotFound, "The tree is empty",
          $"There are no keys, so nothing between {low} and {high} can be found."));
      else if (rules.IsBPlus)
        RangeBPlus(rec, root, low, high, found);
      else
        RangeBTree(rec, root, NodePath.Root, low, high, found);

      if (root is not null)
        rec.Add(new Step(root, found.Count > 0 ? Phase.Done : Phase.NotFound,
          found.Count > 0
            ? $"Found {found.Count} key{(found.Count == 1 ? "" : "s")} from {low} to {high}"
            : $"No keys between {low} and {high}",
          found.Count > 0 ? "In order: " + string.Join(", ", found) + "." :
            "Every place those keys could be has been checked."));
      return new Operation("search range", low, root, root, rec.Freeze()) { KeyEnd = high };
    }

    private static void RangeBPlus(Recorder rec, StepNode root, int low, int high, List<int> found)
    {
      Descent start = Descender.Walk(rec, root, low, "find the first key of the range from", true);
      List<NodePath> leaves = LeafPaths(root, NodePath.Root);
      int leafIndex = leaves.IndexOf(start.Path);
      while (true)
      {
        NodePath path = leaves[leafIndex];
        StepNode leaf = TreePaths.NodeAt(root, path);
        var hits = Enumerable.Range(0, leaf.Keys.Length)
          .Where(i => leaf.Keys[i] >= low && leaf.Keys[i] <= high).ToList();
        found.AddRange(hits.Select(i => leaf.Keys[i]));
        bool passedEnd = leaf.Keys.Any(k => k >= high);
        bool lastLeaf = leafIndex == leaves.Count - 1;
        string why = passedEnd ? $"This leaf already reaches {high}, the end of the range, so we can stop."
          : lastLeaf ? "This is the last leaf, so we can stop."
          : "Nothing here is past the end of the range yet, so we continue to the next leaf.";
        rec.Add(new Step(root, hits.Count > 0 ? Phase.Found : Phase.Check,
          hits.Count > 0
            ? $"Collect {string.Join(", ", hits.Select(i => leaf.Keys[i]))} from {leaf.Label()}"
            : $"No keys in range in {leaf.Label()}",
          why)
        { Focus = path, Marked = hits.Select(i => new Cell(path, i)).ToImmutableArray() });
        if (passedEnd || lastLeaf)
          return;
        leafIndex++;
        NodePath next = leaves[leafIndex];
        rec.Add(new Step(root, Phase.FollowLink,
          $"Follow the leaf link to {TreePaths.NodeAt(root, next).Label()}",
          "B+ tree leaves are linked left to right, so we slide straight to the next leaf " +
          "without going back up the tree. This is what makes range searches fast.")
        { Focus = next, LinkTo = next });
      }
    }

    private static void RangeBTree(Recorder rec, StepNode root, NodePath path, int low, int high,
      List<int> found)
    {
      StepNode node = TreePaths.NodeAt(root, path);
      var hits = Enumerable.Range(0, node.Keys.Length)
        .Where(i => node.Keys[i] >= low && node.Keys[i] <= high).ToList();
      rec.Add(new Step(root, hits.Count > 0 ? Phase.Found : Phase.Check,
        (path.IsRoot ? "Start at the root " : "Look at ") + node.Label(),
        (hits.Count > 0
          ? $"Keys here between {low} and {high}: {string.Join(", ", hits.Select(i => node.Keys[i]))}. "
          : $"No key in this node is between {low} and {high}. ") +
        (node.IsLeaf ? "It is a leaf, so there is nothing below it."
          : "Next we only visit children whose keys could be in the range."))
      { Focus = path, Marked = hits.Select(i => new Cell(path, i)).ToImmutableArray() });

      if (node.IsLeaf)
      {
        found.AddRange(hits.Select(i => node.Keys[i]));
        return;
      }
      // In-order: child 0, key 0, child 1, key 1, ... keeps the collected keys sorted.
      for (int i = 0; i <= node.Keys.Length; i++)
      {
        bool mayHaveSmaller = i == node.Keys.Length || node.Keys[i] > low;
        bool mayHaveBigger = i == 0 || node.Keys[i - 1] < high;
        if (mayHaveSmaller && mayHaveBigger)
        {
          NodePath child = path.Child(i);
          rec.Add(new Step(root, Phase.MoveDown,
            $"Go down to {TreePaths.NodeAt(root, child).Label()}",
            $"From {node.Label()}, this child can hold keys between {low} and {high}, so we " +
            "visit it. Children that can only hold smaller or bigger keys are skipped.")
          { Focus = child, EdgeTo = child });
          RangeBTree(rec, root, child, low, high, found);
        }
        if (i < node.Keys.Length && node.Keys[i] >= low && node.Keys[i] <= high)
          found.Add(node.Keys[i]);
      }
    }

    /// <summary>The stored keys from low to high, in order. For a B+ tree only the
    /// leaves count: internal keys are copies.</summary>
    public static List<int> KeysInRange(StepNode? root, int low, int high, Rules rules)
    {
      IEnumerable<int> stored = root is null ? Enumerable.Empty<int>()
        : rules.IsBPlus
          ? LeafPaths(root, NodePath.Root).SelectMany(p => TreePaths.NodeAt(root, p).Keys)
          : TreePaths.AllKeys(root);
      return stored.Where(k => k >= low && k <= high).ToList();
    }

    /// <summary>All leaf paths, left to right.</summary>
    public static List<NodePath> LeafPaths(StepNode node, NodePath path)
    {
      if (node.IsLeaf)
        return new List<NodePath> { path };
      var result = new List<NodePath>();
      for (int i = 0; i < node.Children.Length; i++)
        result.AddRange(LeafPaths(node.Children[i], path.Child(i)));
      return result;
    }
  }
}
