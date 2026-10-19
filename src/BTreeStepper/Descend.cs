namespace BTreeStepper
{
  /// <summary>Where the walk stopped, and whether the key was there.</summary>
  public sealed record Descent(NodePath Path, int? FoundIndex, int Position);

  /// <summary>
  /// The walk from the root down to a key, shared by search, insert and delete.
  /// Each comparison is its own step, so the learner sees why the walk goes
  /// left, right, or between two keys.
  /// </summary>
  public static class Descender
  {
    public static Descent Walk(Recorder rec, StepNode root, int key, string goal)
    {
      rec.Add(new Step(root, Phase.Start, $"Start at the root {root.Label()}",
        $"To {goal} {key}, we always begin at the top of the tree and work our way " +
        $"down, comparing {key} with the keys we meet.")
      { Focus = NodePath.Root });

      NodePath path = NodePath.Root;
      while (true)
      {
        StepNode node = TreePaths.NodeAt(root, path);
        (int position, bool found) = CompareKeys(rec, root, path, node, key);
        if (found)
          return new Descent(path, position, position);
        if (node.IsLeaf)
        {
          rec.Add(new Step(root, Phase.Check, $"{node.Label()} is a leaf",
            "A leaf has no children below it, so the walk ends here. " +
            $"If {key} were in the tree, it would have to be in this node.")
          { Focus = path });
          return new Descent(path, null, position);
        }
        path = path.Child(position);
        rec.Add(new Step(root, Phase.MoveDown,
          $"Go down to {TreePaths.NodeAt(root, path).Label()}",
          DirectionText(node, position, key))
        { Focus = path, EdgeTo = path });
      }
    }

    private static (int Position, bool Found) CompareKeys(Recorder rec, StepNode root,
      NodePath path, StepNode node, int key)
    {
      for (int i = 0; i < node.Keys.Length; i++)
      {
        int k = node.Keys[i];
        if (key == k)
        {
          rec.Add(new Step(root, Phase.Compare, $"Compare {key} with {k}: they are equal",
            $"{key} = {k}, so we found {key} in {node.Label()}.")
          { Focus = path, CompareIndex = i });
          return (i, true);
        }
        if (key < k)
        {
          rec.Add(new Step(root, Phase.Compare, $"Compare {key} with {k}: {key} is smaller",
            $"{key} < {k}. Keys are sorted left to right, so {key} must be on the left " +
            $"side of {k}. We stop comparing here.")
          { Focus = path, CompareIndex = i });
          return (i, false);
        }
        string more = i + 1 < node.Keys.Length
          ? "Check the next key."
          : $"There are no more keys, so {key} is bigger than all of them.";
        rec.Add(new Step(root, Phase.Compare, $"Compare {key} with {k}: {key} is bigger",
          $"{key} > {k}, so {key} belongs to the right of {k}. {more}")
        { Focus = path, CompareIndex = i });
      }
      return (node.Keys.Length, false);
    }

    private static string DirectionText(StepNode node, int position, int key)
    {
      var keys = node.Keys;
      string where, why;
      if (position == 0)
      {
        where = $"the pointer to the LEFT of {keys[0]}";
        why = $"every key down there is smaller than {keys[0]}";
      }
      else if (position == keys.Length)
      {
        where = $"the pointer to the RIGHT of {keys[^1]}";
        why = $"every key down there is bigger than {keys[^1]}";
      }
      else
      {
        int low = keys[position - 1], high = keys[position];
        where = $"the pointer BETWEEN {low} and {high}";
        why = $"every key down there is between {low} and {high}";
      }
      return $"We follow {where}, because {why} — and that is where {key} fits.";
    }
  }
}
