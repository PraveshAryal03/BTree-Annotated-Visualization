using System.Collections.Immutable;

namespace BTreeStepper
{
  /// <summary>
  /// The parts of insert and delete that differ in a B+ tree. Every key lives in
  /// a leaf; internal keys are signposts (copies) meaning "keys at least this
  /// big are to my right". Internal nodes split, borrow and merge exactly like a
  /// B-tree, so only the leaf versions are here.
  /// </summary>
  public static partial class StepAlgorithms
  {
    private static (StepNode Tree, NodePath Path) SplitLeafBPlus(Recorder rec, StepNode tree,
      NodePath path)
    {
      StepNode leaf = TreePaths.NodeAt(tree, path);
      int mid = leaf.Keys.Length / 2;
      var left = new StepNode(leaf.Keys.Take(mid));
      var right = new StepNode(leaf.Keys.Skip(mid));
      int up = right.Keys[0];
      string why = $"Unlike a B-tree, {up} also STAYS in the leaf {right.Label()}: in a B+ tree " +
        $"every key must be in a leaf. The copy above is only a signpost meaning \"keys from " +
        $"{up} upward are on the right\". The two leaves stay linked: {left.Label()} → {right.Label()}.";

      if (path.IsRoot)
      {
        var newRoot = new StepNode(new[] { up }, new[] { left, right });
        rec.Add(new Step(newRoot, Phase.Split, $"Split the leaf: copy {up} up into a new root",
          $"{why} The leaf was the root, so the signpost goes into a brand-new root and the " +
          "tree grows one level taller.")
        {
          Focus = NodePath.Root,
          Marked = ImmutableArray.Create(new Cell(NodePath.Root, 0), new Cell(NodePath.Of(1), 0)),
        });
        return (newRoot, NodePath.Root);
      }

      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      var newParent = new StepNode(parent.Keys.Insert(index, up),
        parent.Children.RemoveAt(index).InsertRange(index, new[] { left, right }));
      tree = TreePaths.ReplaceAt(tree, parentPath, newParent);
      rec.Add(new Step(tree, Phase.Split, $"Split the leaf: copy {up} up into the parent",
        $"{why} Now we check whether the parent got too full.")
      {
        Focus = parentPath,
        Marked = ImmutableArray.Create(new Cell(parentPath, index),
          new Cell(parentPath.Child(index + 1), 0)),
      });
      return (tree, parentPath);
    }

    private static StepNode BorrowLeafBPlus(Recorder rec, StepNode tree, NodePath path,
      bool fromLeft)
    {
      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      StepNode node = parent.Children[index];
      int sepIndex = fromLeft ? index - 1 : index;
      int sibIndex = fromLeft ? index - 1 : index + 1;
      StepNode sibling = parent.Children[sibIndex];
      int oldSign = parent.Keys[sepIndex];

      int moved;
      StepNode newNode, newSibling;
      int newSign, markedAt;
      if (fromLeft)
      {
        moved = sibling.Keys[^1];
        newNode = new StepNode(node.Keys.Insert(0, moved));
        newSibling = new StepNode(sibling.Keys.RemoveAt(sibling.Keys.Length - 1));
        newSign = moved;
        markedAt = 0;
      }
      else
      {
        moved = sibling.Keys[0];
        newNode = new StepNode(node.Keys.Add(moved));
        newSibling = new StepNode(sibling.Keys.RemoveAt(0));
        newSign = newSibling.Keys[0];
        markedAt = node.Keys.Length;
      }
      tree = TreePaths.ReplaceAt(tree, parentPath,
        new StepNode(parent.Keys.SetItem(sepIndex, newSign), parent.Children));
      tree = TreePaths.ReplaceAt(tree, parentPath.Child(sibIndex), newSibling);
      tree = TreePaths.ReplaceAt(tree, path, newNode);
      string side = fromLeft ? "left" : "right";
      rec.Add(new Step(tree, Phase.Borrow,
        $"Borrow {moved} from the {side} leaf, then update the signpost",
        $"In a B+ tree, leaves can pass a key straight across because all keys live in the " +
        $"leaves. {moved} moves into the short leaf. The signpost between the two leaves " +
        $"must still say where the right leaf starts, so it changes from {oldSign} to {newSign}.")
      {
        Focus = path,
        Marked = ImmutableArray.Create(new Cell(path, markedAt), new Cell(parentPath, sepIndex)),
      });
      return tree;
    }

    private static (StepNode Tree, NodePath Path) MergeLeavesBPlus(Recorder rec, StepNode tree,
      NodePath path)
    {
      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      int leftIndex = index > 0 ? index - 1 : index;
      StepNode left = parent.Children[leftIndex], right = parent.Children[leftIndex + 1];
      int sign = parent.Keys[leftIndex];
      var merged = new StepNode(left.Keys.AddRange(right.Keys));
      var newParent = new StepNode(parent.Keys.RemoveAt(leftIndex),
        parent.Children.RemoveRange(leftIndex, 2).Insert(leftIndex, merged));
      tree = TreePaths.ReplaceAt(tree, parentPath, newParent);
      NodePath mergedPath = parentPath.Child(leftIndex);
      rec.Add(new Step(tree, Phase.Merge,
        $"Merge leaves: {left.Label()} + {right.Label()} → {merged.Label()}",
        "No neighbouring leaf can spare a key, so we join the two leaves into one. Unlike a " +
        $"B-tree, the parent's signpost {sign} does not come down — it was only a copy — so it " +
        "is simply removed. The parent lost a key, so we check it next.")
      { Focus = mergedPath });
      return (tree, parentPath);
    }

    /// <summary>
    /// After deleting <paramref name="key"/>, an internal signpost may still show it.
    /// Searches would still work, but a signpost naming a deleted key confuses
    /// learners, so replace it with the smallest key to its right.
    /// </summary>
    private static StepNode? RefreshSignpost(Recorder rec, StepNode? tree, int key)
    {
      if (tree is null) return null;
      (NodePath Path, int Index)? hit = FindInternalKey(tree, NodePath.Root, key);
      if (hit is not (NodePath path, int index)) return tree;

      StepNode holder = TreePaths.NodeAt(tree, path);
      StepNode leftmost = holder.Children[index + 1];
      while (!leftmost.IsLeaf)
        leftmost = leftmost.Children[0];
      int replacement = leftmost.Keys[0];
      tree = TreePaths.ReplaceAt(tree, path,
        new StepNode(holder.Keys.SetItem(index, replacement), holder.Children));
      rec.Add(new Step(tree, Phase.Check, $"Update the signpost {key} → {replacement}",
        $"{key} is gone from the leaves, but a signpost above still showed {key}. Searches " +
        $"would still work, but it is clearer to make the signpost name a real key: the " +
        $"smallest key on its right, {replacement}.")
      { Focus = path, Marked = ImmutableArray.Create(new Cell(path, index)) });
      return tree;
    }

    private static (NodePath, int)? FindInternalKey(StepNode node, NodePath path, int key)
    {
      if (node.IsLeaf) return null;
      int index = node.Keys.IndexOf(key);
      if (index >= 0) return (path, index);
      for (int i = 0; i < node.Children.Length; i++)
        if (FindInternalKey(node.Children[i], path.Child(i), key) is (NodePath, int) found)
          return found;
      return null;
    }
  }
}
