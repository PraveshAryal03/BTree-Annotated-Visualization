namespace BTreeStepper
{
  public static partial class StepAlgorithms
  {
    public static Operation Search(StepNode? root, int key, Rules? rules = null)
    {
      bool bPlus = rules?.IsBPlus ?? false;
      var rec = new Recorder();
      if (root is null)
      {
        rec.Add(new Step(null, Phase.NotFound, "The tree is empty",
          $"There are no keys, so {key} cannot be found."));
        return new Operation("search", key, root, root, rec.Freeze());
      }

      Descent found = Descender.Walk(rec, root, key, "find", bPlus);
      if (found.FoundIndex is null)
        rec.Add(new Step(root, Phase.NotFound, $"{key} is not in the tree",
          $"We checked every node where {key} could be and reached a leaf without finding it.")
        { Focus = found.Path });
      else
        rec.Add(new Step(root, Phase.Found, $"Found {key}!",
          "Notice we only visited one node per level. That is why " +
          (bPlus ? "B+ tree" : "B-tree") + " search is fast even for huge trees.")
        { Focus = found.Path, CompareIndex = found.FoundIndex });
      return new Operation("search", key, root, root, rec.Freeze());
    }
  }
}
