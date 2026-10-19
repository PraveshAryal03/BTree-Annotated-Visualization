using System.Collections.Immutable;

namespace BTreeStepper
{
  /// <summary>
  /// Deletion, using the strategy most textbooks use for order-m trees:
  /// find the key; if it sits in an internal node, swap in its predecessor so
  /// the removal always happens in a leaf; then repair any node that dropped
  /// below the minimum by borrowing from a sibling, or merging with one.
  /// </summary>
  public static partial class StepAlgorithms
  {
    public static Operation Delete(StepNode? root, int key, Rules rules)
    {
      var rec = new Recorder();
      if (root is null)
      {
        rec.Add(new Step(null, Phase.NotFound, "The tree is empty",
          $"There are no keys at all, so {key} cannot be deleted."));
        return new Operation("delete", key, root, root, rec.Freeze());
      }

      Descent found = Descender.Walk(rec, root, key, "delete", rules.IsBPlus);
      if (found.FoundIndex is not int index)
      {
        rec.Add(new Step(root, Phase.NotFound, $"{key} is not in the tree",
          "We reached a leaf without finding it, so nothing is deleted.")
        { Focus = found.Path });
        return new Operation("delete", key, root, root, rec.Freeze());
      }

      StepNode tree;
      NodePath leafPath;
      if (TreePaths.NodeAt(root, found.Path).IsLeaf)
      {
        tree = RemoveFromLeaf(rec, root, found.Path, index, key);
        leafPath = found.Path;
      }
      else
      {
        (tree, leafPath) = ReplaceWithPredecessor(rec, root, found.Path, index, key);
      }
      StepNode? result = FixUnderflow(rec, tree, leafPath, rules);
      if (rules.IsBPlus)
        result = RefreshSignpost(rec, result, key);
      return rec.Finish("delete", key, root, result, rules);
    }

    private static StepNode RemoveFromLeaf(Recorder rec, StepNode root, NodePath path, int index,
      int key)
    {
      StepNode leaf = TreePaths.NodeAt(root, path);
      var newLeaf = new StepNode(leaf.Keys.RemoveAt(index));
      StepNode tree = TreePaths.ReplaceAt(root, path, newLeaf);
      rec.Add(new Step(tree, Phase.Remove, $"Remove {key} from the leaf",
        $"{key} is in a leaf, so we can simply take it out. The leaf is now {newLeaf.Label()}.")
      { Focus = path });
      return tree;
    }

    private static (StepNode Tree, NodePath LeafPath) ReplaceWithPredecessor(Recorder rec,
      StepNode root, NodePath path, int index, int key)
    {
      rec.Add(new Step(root, Phase.Check, $"{key} is in an internal node",
        $"We can't just remove {key}: it separates the children below it. Instead we replace " +
        $"it with its predecessor — the largest key that is smaller than {key}. It lives in " +
        "the left subtree, as far right as possible.")
      { Focus = path, CompareIndex = index });

      NodePath leafPath = path.Child(index);
      rec.Add(new Step(root, Phase.MoveDown, $"Go down to the left of {key}",
        $"Everything in this subtree is smaller than {key}.")
      { Focus = leafPath, EdgeTo = leafPath });
      while (!TreePaths.NodeAt(root, leafPath).IsLeaf)
      {
        leafPath = leafPath.Child(TreePaths.NodeAt(root, leafPath).Children.Length - 1);
        rec.Add(new Step(root, Phase.MoveDown, "Keep going down the right-most pointer",
          "Going right always leads to bigger keys, so the largest key in this subtree is in " +
          "the right-most leaf.")
        { Focus = leafPath, EdgeTo = leafPath });
      }

      StepNode leaf = TreePaths.NodeAt(root, leafPath);
      int pred = leaf.Keys[^1];
      StepNode holder = TreePaths.NodeAt(root, path);
      StepNode tree = TreePaths.ReplaceAt(root, path,
        new StepNode(holder.Keys.SetItem(index, pred), holder.Children));
      tree = TreePaths.ReplaceAt(tree, leafPath, new StepNode(leaf.Keys.RemoveAt(leaf.Keys.Length - 1)));
      rec.Add(new Step(tree, Phase.Remove, $"Move {pred} up to take {key}'s place",
        $"{pred} is the last key of the leaf, so it is the predecessor. It moves up to replace " +
        $"{key}; the tree stays sorted because {pred} is still bigger than everything on its " +
        $"left. The leaf loses {pred}.")
      { Focus = path, Marked = ImmutableArray.Create(new Cell(path, index)) });
      return (tree, leafPath);
    }

    private static StepNode? FixUnderflow(Recorder rec, StepNode tree, NodePath path, Rules rules)
    {
      while (true)
      {
        StepNode node = TreePaths.NodeAt(tree, path);
        if (path.IsRoot)
          return FixRoot(rec, tree, rules);
        if (node.Keys.Length >= rules.MinKeys)
        {
          rec.Add(new Step(tree, Phase.Check, $"{node.Label()} has enough keys",
            $"It has {node.Keys.Length} key(s); the minimum is {rules.MinKeys}. " +
            "No repair is needed.")
          { Focus = path });
          return tree;
        }
        rec.Add(new Step(tree, Phase.Check, $"Too few keys: {node.Label()}",
          $"Every node except the root needs at least {rules.MinKeys} key(s). This one has " +
          $"{node.Keys.Length}, so we must repair it. First we look at its neighbours " +
          "(siblings) for a spare key.")
        { Focus = path, Warn = ImmutableArray.Create(path) });
        StepNode? repaired = TryBorrow(rec, tree, path, rules);
        if (repaired is not null)
          return repaired;
        (tree, path) = rules.IsBPlus && node.IsLeaf
          ? MergeLeavesBPlus(rec, tree, path)
          : Merge(rec, tree, path);
      }
    }

    private static StepNode? FixRoot(Recorder rec, StepNode tree, Rules rules)
    {
      if (!tree.Keys.IsEmpty)
      {
        if (!tree.IsLeaf)
          rec.Add(new Step(tree, Phase.Check, $"The root {tree.Label()} is fine",
            "The root is the one node allowed to have fewer keys than the minimum, as long " +
            "as it has at least one. No more repair needed.")
          { Focus = NodePath.Root });
        return tree;
      }
      if (tree.IsLeaf)
      {
        rec.Add(new Step(null, Phase.Remove, "The tree is now empty",
          "We removed the last key, so there are no nodes left."));
        return null;
      }
      StepNode newRoot = tree.Children[0];
      rec.Add(new Step(newRoot, Phase.Merge, "The root is empty, so its only child becomes the root",
        "After the merge the old root has no keys left. We drop it and the tree becomes one " +
        $"level shorter. This is the only way a {rules.TreeName} shrinks.")
      { Focus = NodePath.Root });
      return newRoot;
    }

    private static StepNode? TryBorrow(Recorder rec, StepNode tree, NodePath path, Rules rules)
    {
      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      foreach ((string side, int sibIndex) in new[] { ("left", index - 1), ("right", index + 1) })
      {
        if (sibIndex < 0 || sibIndex >= parent.Children.Length)
          continue;
        StepNode sibling = parent.Children[sibIndex];
        bool spare = sibling.Keys.Length > rules.MinKeys;
        rec.Add(new Step(tree, Phase.Check, $"Look at the {side} sibling {sibling.Label()}",
          spare
            ? $"It has {sibling.Keys.Length} keys, more than the minimum {rules.MinKeys}, so it can lend one."
            : $"It has only {sibling.Keys.Length} key(s) — the minimum — so it cannot lend one " +
              "without breaking the rule itself.")
        { Focus = parentPath.Child(sibIndex), Warn = ImmutableArray.Create(path) });
        if (spare)
          return rules.IsBPlus && sibling.IsLeaf
            ? BorrowLeafBPlus(rec, tree, path, side == "left")
            : Borrow(rec, tree, path, side == "left");
      }
      return null;
    }

    private static StepNode Borrow(Recorder rec, StepNode tree, NodePath path, bool fromLeft)
    {
      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      StepNode node = parent.Children[index];
      int sepIndex = fromLeft ? index - 1 : index;
      int sibIndex = fromLeft ? index - 1 : index + 1;
      StepNode sibling = parent.Children[sibIndex];
      int down = parent.Keys[sepIndex];
      int up;
      StepNode newNode, newSibling;
      int markedAt;
      if (fromLeft)
      {
        up = sibling.Keys[^1];
        newNode = new StepNode(node.Keys.Insert(0, down),
          sibling.IsLeaf ? node.Children : node.Children.Insert(0, sibling.Children[^1]));
        newSibling = new StepNode(sibling.Keys.RemoveAt(sibling.Keys.Length - 1),
          sibling.IsLeaf ? sibling.Children : sibling.Children.RemoveAt(sibling.Children.Length - 1));
        markedAt = 0;
      }
      else
      {
        up = sibling.Keys[0];
        newNode = new StepNode(node.Keys.Add(down),
          sibling.IsLeaf ? node.Children : node.Children.Add(sibling.Children[0]));
        newSibling = new StepNode(sibling.Keys.RemoveAt(0),
          sibling.IsLeaf ? sibling.Children : sibling.Children.RemoveAt(0));
        markedAt = node.Keys.Length;
      }
      tree = TreePaths.ReplaceAt(tree, parentPath,
        new StepNode(parent.Keys.SetItem(sepIndex, up), parent.Children));
      tree = TreePaths.ReplaceAt(tree, parentPath.Child(sibIndex), newSibling);
      tree = TreePaths.ReplaceAt(tree, path, newNode);
      string subtree = sibling.IsLeaf ? "" :
        " The sibling's nearest child subtree moves across too, so every node keeps one more " +
        "child than keys.";
      rec.Add(new Step(tree, Phase.Borrow,
        $"Borrow through the parent: {up} goes up, {down} comes down",
        $"We can't move {up} straight across, because the parent key {down} sits between the " +
        $"two siblings. So {up} moves up into the parent and {down} moves down into the node " +
        $"that was short. Order is preserved.{subtree}")
      {
        Focus = path,
        Marked = ImmutableArray.Create(new Cell(path, markedAt), new Cell(parentPath, sepIndex)),
      });
      return tree;
    }

    private static (StepNode Tree, NodePath Path) Merge(Recorder rec, StepNode tree, NodePath path)
    {
      NodePath parentPath = path.Parent;
      int index = path.Last;
      StepNode parent = TreePaths.NodeAt(tree, parentPath);
      int leftIndex = index > 0 ? index - 1 : index;
      StepNode left = parent.Children[leftIndex], right = parent.Children[leftIndex + 1];
      int sep = parent.Keys[leftIndex];
      var merged = new StepNode(left.Keys.Add(sep).AddRange(right.Keys),
        left.Children.AddRange(right.Children));
      var newParent = new StepNode(parent.Keys.RemoveAt(leftIndex),
        parent.Children.RemoveRange(leftIndex, 2).Insert(leftIndex, merged));
      tree = TreePaths.ReplaceAt(tree, parentPath, newParent);
      NodePath mergedPath = parentPath.Child(leftIndex);
      rec.Add(new Step(tree, Phase.Merge,
        $"Merge: {left.Label()} + {sep} + {right.Label()} → {merged.Label()}",
        "No sibling can spare a key, so we join the two siblings into one node. The parent " +
        $"key {sep} that separated them comes down into the middle. The result is " +
        $"{merged.Label()}. The parent lost a key, so we check it next.")
      { Focus = mergedPath, Marked = ImmutableArray.Create(new Cell(mergedPath, left.Keys.Length)) });
      return (tree, parentPath);
    }
  }
}
