using System.Collections.Immutable;

namespace BTreeStepper
{
  /// <summary>Step-by-step insert, delete and search on an immutable B-tree of order m.</summary>
  public static partial class StepAlgorithms
  {
    public static Operation Insert(StepNode? root, int key, Rules rules)
    {
      var rec = new Recorder();
      if (root is null)
      {
        var tree = new StepNode(new[] { key });
        rec.Add(new Step(tree, Phase.Insert, $"The tree is empty: {key} becomes the root",
          "There is nothing to compare with yet, so we create the first node and put " +
          $"{key} in it. This node is both the root and a leaf.")
        { Focus = NodePath.Root, Marked = ImmutableArray.Create(new Cell(NodePath.Root, 0)) });
        return rec.Finish("insert", key, root, tree, rules);
      }

      Descent found = Descender.Walk(rec, root, key, "insert", rules.IsBPlus);
      if (found.FoundIndex is not null)
      {
        rec.Add(new Step(root, Phase.Done, $"{key} is already in the tree",
          $"This {rules.TreeName} stores each key only once, so nothing changes.")
        { Focus = found.Path, CompareIndex = found.FoundIndex });
        return new Operation("insert", key, root, root, rec.Freeze());
      }

      StepNode result = PutInLeaf(rec, root, found.Path, found.Position, key);
      result = SplitWhileFull(rec, result, found.Path, rules);
      return rec.Finish("insert", key, root, result, rules);
    }

    private static StepNode PutInLeaf(Recorder rec, StepNode root, NodePath path, int pos, int key)
    {
      StepNode leaf = TreePaths.NodeAt(root, path);
      var newLeaf = new StepNode(leaf.Keys.Insert(pos, key));
      StepNode tree = TreePaths.ReplaceAt(root, path, newLeaf);
      rec.Add(new Step(tree, Phase.Insert, $"Put {key} into the leaf: {newLeaf.Label()}",
        $"New keys are always added to a leaf. {Neighbours(leaf, pos, key)} " +
        "Keys inside a node always stay in sorted order.")
      { Focus = path, Marked = ImmutableArray.Create(new Cell(path, pos)) });
      return tree;
    }

    private static string Neighbours(StepNode leaf, int pos, int key)
    {
      var keys = leaf.Keys;
      if (keys.IsEmpty) return "";
      if (pos == 0) return $"{key} goes first, before {keys[0]}.";
      if (pos == keys.Length) return $"{key} goes last, after {keys[^1]}.";
      return $"{key} goes between {keys[pos - 1]} and {keys[pos]}.";
    }

    private static StepNode SplitWhileFull(Recorder rec, StepNode tree, NodePath path, Rules rules)
    {
      while (true)
      {
        StepNode node = TreePaths.NodeAt(tree, path);
        if (node.Keys.Length <= rules.MaxKeys)
        {
          rec.Add(new Step(tree, Phase.Check,
            $"{node.Label()} has {node.Keys.Length} of {rules.MaxKeys} keys: OK",
            $"Order {rules.Order} allows up to {rules.MaxKeys} keys per node, so no split " +
            "is needed and we are done fixing the tree.")
          { Focus = path });
          return tree;
        }
        int mid = node.Keys.Length / 2;
        rec.Add(new Step(tree, Phase.Split,
          $"Too many keys: {node.Label()} has {node.Keys.Length}",
          $"Order {rules.Order} allows at most {rules.MaxKeys} keys in a node, so this node " +
          "is overfull and must be split into two nodes. " +
          (rules.IsBPlus && node.IsLeaf
            ? $"Its first key in the right half, {node.Keys[mid]}, will be COPIED up as a signpost."
            : $"The middle key, {node.Keys[mid]}, is the one that will move up."))
        { Focus = path, CompareIndex = mid, Warn = ImmutableArray.Create(path) });
        (tree, path) = rules.IsBPlus && node.IsLeaf
          ? SplitLeafBPlus(rec, tree, path)
          : Split(rec, tree, path);
      }
    }

    private static (StepNode Tree, NodePath Path) Split(Recorder rec, StepNode tree, NodePath path)
    {
      StepNode node = TreePaths.NodeAt(tree, path);
      int mid = node.Keys.Length / 2;
      int median = node.Keys[mid];
      var left = new StepNode(node.Keys.Take(mid), node.Children.Take(mid + 1));
      var right = new StepNode(node.Keys.Skip(mid + 1), node.Children.Skip(mid + 1));
      string halves = $"{left.Label()} and {right.Label()}";
      string why = $"We pick the middle key {median} so the two halves are the same size " +
        "(or as close as possible).";

      if (path.IsRoot)
      {
        var newRoot = new StepNode(new[] { median }, new[] { left, right });
        rec.Add(new Step(newRoot, Phase.Split,
          $"Split: {median} moves up and becomes the new root",
          $"{why} The node was the root, so there is no parent to receive {median}; we " +
          $"create a new root. The rest becomes {halves}. " +
          "This is the only way a B-tree grows taller.")
        { Focus = NodePath.Root, Marked = ImmutableArray.Create(new Cell(NodePath.Root, 0)) });
        return (newRoot, NodePath.Root);
      }

      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      var newParent = new StepNode(
        parent.Keys.Insert(index, median),
        parent.Children.RemoveAt(index).InsertRange(index, new[] { left, right }));
      tree = TreePaths.ReplaceAt(tree, parentPath, newParent);
      rec.Add(new Step(tree, Phase.Split, $"Split: {median} moves up into the parent",
        $"{why} {median} goes up into the parent, and the keys left behind become two " +
        $"nodes: {halves}. Now we check whether the parent itself got too full.")
      { Focus = parentPath, Marked = ImmutableArray.Create(new Cell(parentPath, index)) });
      return (tree, parentPath);
    }
  }
}
