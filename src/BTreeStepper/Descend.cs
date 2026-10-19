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
    /// <param name="signposts">True for a B+ tree: keys in internal nodes are only
    /// signposts, so a match there means "go right", not "found".</param>
    public static Descent Walk(Recorder rec, StepNode root, int key, string goal,
      bool signposts = false)
    {
      rec.Add(new Step(root, Phase.Start, $"Start at the root {root.Label()}",
        $"To {goal} {key}, we always begin at the top of the tree and work our way " +
        $"down, comparing {key} with the keys we meet.")
      { Focus = NodePath.Root });

      NodePath path = NodePath.Root;
      while (true)
      {
        StepNode node = TreePaths.NodeAt(root, path);
        (int position, bool found) = CompareKeys(rec, root, path, node, key,
          signposts && !node.IsLeaf);
        if (found)
          return new Descent(path, position, position);
        if (node.IsLeaf)
        {
          rec.Add(new Step(root, Phase.Check, $"{node.Label()} is a leaf",
            "A leaf has no children below it, so the walk ends here. " +
            (signposts ? "In a B+ tree every key is stored in a leaf. " : "") +
            $"If {key} were in the tree, it would have to be in this node.")
          { Focus = path });
          return new Descent(path, null, position);
        }
        path = path.Child(position);
        StepNode next = TreePaths.NodeAt(root, path);
        rec.Add(new Step(root, Phase.MoveDown,
          $"Go down to {(next.IsLeaf ? "the leaf " : "")}{next.Label()}",
          DirectionText(node, position, key, signposts))
        { Focus = path, EdgeTo = path });
      }
    }

    private static (int Position, bool Found) CompareKeys(Recorder rec, StepNode root,
      NodePath path, StepNode node, int key, bool isSignpostNode)
    {
      for (int i = 0; i < node.Keys.Length; i++)
      {
        int k = node.Keys[i];
        if (key == k && isSignpostNode)
        {
          string next = i + 1 < node.Keys.Length ? "Check the next key." : "That is the last key here.";
          rec.Add(new Step(root, Phase.Compare, $"Compare {key} with {k}: equal to a signpost",
            $"{key} = {k}, but in a B+ tree the keys up here are only signposts (copies). " +
            $"The real {k} is stored in a leaf, and keys equal to a signpost always live to " +
            $"its RIGHT. So we keep going right. {next}")
          { Focus = path, CompareIndex = i });
          continue;
        }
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

    private static string DirectionText(StepNode node, int position, int key, bool signposts)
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
        why = signposts
          ? $"every key down there is {keys[^1]} or bigger"
          : $"every key down there is bigger than {keys[^1]}";
      }
      else
      {
        int low = keys[position - 1], high = keys[position];
        where = $"the pointer BETWEEN {low} and {high}";
        why = signposts
          ? $"every key down there is at least {low} and smaller than {high}"
          : $"every key down there is between {low} and {high}";
      }
      return $"We follow {where}, because {why} — and that is where {key} fits.";
    }
  }
}
