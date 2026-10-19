/**
Desc: Tests for the B+ tree mode and range search of the step-by-step engine.
*/
using BTreeStepper;

namespace tests
{
  internal static class BPlusHelpers
  {
    public static StepNode? Build(IEnumerable<int> keys, int order = 3)
    {
      var rules = new Rules(order, TreeKind.BPlusTree);
      StepNode? tree = null;
      foreach (int k in keys)
        tree = StepAlgorithms.Insert(tree, k, rules).After;
      return tree;
    }

    public static List<int> LeafKeys(StepNode? tree) => tree is null ? new List<int>() :
      StepAlgorithms.LeafPaths(tree, NodePath.Root)
        .SelectMany(p => TreePaths.NodeAt(tree, p).Keys).ToList();

    /// <summary>Fail if the tree breaks any B+ tree rule.</summary>
    public static void AssertValid(StepNode? tree, Rules rules)
    {
      if (tree is null) return;
      List<int> leafKeys = LeafKeys(tree);
      Assert.That(leafKeys, Is.EqualTo(leafKeys.Distinct().OrderBy(k => k).ToList()),
        "leaf keys sorted & unique");
      var depths = new HashSet<int>();
      Check(tree, rules, 0, depths, isRoot: true, leafKeys.ToHashSet());
      Assert.That(depths, Has.Count.EqualTo(1), "all leaves on the same level");
    }

    private static void Check(StepNode node, Rules rules, int depth, HashSet<int> depths,
      bool isRoot, HashSet<int> leafKeys)
    {
      Assert.That(node.Keys.Length, Is.LessThanOrEqualTo(rules.MaxKeys), node.Label());
      Assert.That(node.Keys.Length, Is.GreaterThanOrEqualTo(isRoot ? 1 : rules.MinKeys), node.Label());
      if (node.IsLeaf)
      {
        depths.Add(depth);
        return;
      }
      Assert.That(node.Children.Length, Is.EqualTo(node.Keys.Length + 1));
      for (int i = 0; i < node.Keys.Length; i++)
      {
        int sign = node.Keys[i];
        Assert.That(leafKeys, Does.Contain(sign), $"signpost {sign} must name a real key");
        Assert.That(LeafKeys(node.Children[i]).Max(), Is.LessThan(sign), node.Label());
        Assert.That(LeafKeys(node.Children[i + 1]).Min(), Is.EqualTo(sign),
          $"signpost {sign} must equal the smallest key on its right");
      }
      foreach (StepNode child in node.Children)
        Check(child, rules, depth + 1, depths, isRoot: false, leafKeys);
    }
  }

  [TestFixture]
  public class StepperBPlusTests
  {
    private static readonly Rules Order3 = new(3, TreeKind.BPlusTree);

    [Test]
    public void LeafSplitCopiesKeyUp()
    {
      StepNode tree = BPlusHelpers.Build(new[] { 10, 20, 30 })!;
      Assert.That(tree.Keys, Is.EqualTo(new[] { 20 }));
      Assert.That(BPlusHelpers.LeafKeys(tree), Is.EqualTo(new[] { 10, 20, 30 }),
        "20 stays in a leaf as well as being a signpost");
    }

    [Test]
    public void SearchDoesNotStopAtSignpost()
    {
      StepNode tree = BPlusHelpers.Build(new[] { 10, 20, 30 })!;
      Operation op = StepAlgorithms.Search(tree, 20, Order3);
      Assert.That(op.Steps.Any(s => s.Title.Contains("equal to a signpost")));
      Step found = op.Steps[^1];
      Assert.That(found.Phase, Is.EqualTo(Phase.Found));
      Assert.That(found.Focus, Is.EqualTo(NodePath.Of(1)), "found in the right leaf, not the root");
    }

    [Test]
    public void DeleteUpdatesSignpost()
    {
      StepNode tree = BPlusHelpers.Build(new[] { 10, 20, 30, 40 })!; // [20|30] -> [10] [20] [30|40]
      Operation op = StepAlgorithms.Delete(tree, 30, Order3);
      Assert.That(BPlusHelpers.LeafKeys(op.After), Does.Not.Contain(30));
      BPlusHelpers.AssertValid(op.After, Order3);
    }

    [Test]
    public void LeafMergeRemovesSignpost()
    {
      StepNode tree = BPlusHelpers.Build(new[] { 10, 20, 30 })!; // [20] -> [10] [20|30]
      Operation del20 = StepAlgorithms.Delete(tree, 20, Order3);
      Operation del30 = StepAlgorithms.Delete(del20.After, 30, Order3);
      Assert.That(del30.After!.SameAs(new StepNode(new[] { 10 })), del30.After.ToString());
      Assert.That(del30.Steps.Any(s => s.Phase == Phase.Merge));
    }

    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    public void RandomInsertsAndDeletesKeepTreeValid(int order)
    {
      var rng = new Random(7 * order);
      var rules = new Rules(order, TreeKind.BPlusTree);
      List<int> keys = Enumerable.Range(0, 600).OrderBy(_ => rng.Next()).Take(150).ToList();
      StepNode? tree = null;
      foreach (int k in keys)
      {
        Operation op = StepAlgorithms.Insert(tree, k, rules);
        foreach (Step step in op.Steps)
          StepTestHelpers.AssertStepPathsExist(step);
        tree = op.After;
        BPlusHelpers.AssertValid(tree, rules);
      }
      var remaining = keys.ToHashSet();
      foreach (int k in keys.OrderBy(_ => rng.Next()).ToList())
      {
        Operation op = StepAlgorithms.Delete(tree, k, rules);
        foreach (Step step in op.Steps)
          StepTestHelpers.AssertStepPathsExist(step);
        tree = op.After;
        remaining.Remove(k);
        BPlusHelpers.AssertValid(tree, rules);
        Assert.That(BPlusHelpers.LeafKeys(tree).ToHashSet().SetEquals(remaining));
      }
      Assert.That(tree, Is.Null);
    }

    [TestCase(TreeKind.BTree)]
    [TestCase(TreeKind.BPlusTree)]
    public void RangeSearchFindsExactlyTheKeysInRange(TreeKind kind)
    {
      var rng = new Random(42);
      for (int order = Rules.MinOrder; order <= Rules.MaxOrder; order++)
      {
        var rules = new Rules(order, kind);
        List<int> keys = Enumerable.Range(0, 300).OrderBy(_ => rng.Next()).Take(80).ToList();
        StepNode? tree = null;
        foreach (int k in keys)
          tree = StepAlgorithms.Insert(tree, k, rules).After;
        for (int trial = 0; trial < 20; trial++)
        {
          int low = rng.Next(0, 300), high = low + rng.Next(0, 60);
          Operation op = StepAlgorithms.RangeSearch(tree, low, high, rules);
          var expected = keys.Where(k => k >= low && k <= high).OrderBy(k => k).ToList();
          Step last = op.Steps[^1];
          if (expected.Count == 0)
            Assert.That(last.Phase, Is.EqualTo(Phase.NotFound));
          else
            Assert.That(last.Detail, Is.EqualTo("In order: " + string.Join(", ", expected) + "."));
          foreach (Step step in op.Steps)
            StepTestHelpers.AssertStepPathsExist(step);
          Assert.That(op.Name, Is.EqualTo($"Search range {low}–{high}"));
        }
      }
    }

    [Test]
    public void BPlusRangeFollowsLeafLinks()
    {
      StepNode tree = BPlusHelpers.Build(Enumerable.Range(1, 12).Select(i => i * 10))!;
      Operation op = StepAlgorithms.RangeSearch(tree, 20, 90, Order3);
      Assert.That(op.Steps.Count(s => s.Phase == Phase.FollowLink), Is.GreaterThan(1));
      Assert.That(op.Steps.Where(s => s.Phase == Phase.FollowLink).All(s => s.LinkTo is not null));
    }

    [Test]
    public void ParseRangeValidatesInput()
    {
      Assert.That(KeyParser.ParseRange("20", " 50 "), Is.EqualTo((20, 50)));
      Assert.That(Assert.Throws<FormatException>(() => KeyParser.ParseRange("", "5"))!.Message,
        Does.Contain("both ends"));
      Assert.That(Assert.Throws<FormatException>(() => KeyParser.ParseRange("1 2", "5"))!.Message,
        Does.Contain("single number"));
      Assert.That(Assert.Throws<FormatException>(() => KeyParser.ParseRange("9", "5"))!.Message,
        Does.Contain("small to big"));
    }

    [Test]
    public void KeysInRangeIgnoresBPlusSignposts()
    {
      StepNode tree = BPlusHelpers.Build(new[] { 10, 20, 30, 40, 50 })!;
      Assert.That(StepAlgorithms.KeysInRange(tree, 15, 45, Order3), Is.EqualTo(new[] { 20, 30, 40 }));
      Assert.That(StepAlgorithms.KeysInRange(null, 0, 9, Order3), Is.Empty);
    }

    [Test]
    public void RangeSearchRejectsBackwardsRangeAndHandlesEmptyTree()
    {
      Assert.Throws<ArgumentException>(() => StepAlgorithms.RangeSearch(null, 5, 1, Order3));
      Assert.That(StepAlgorithms.RangeSearch(null, 1, 5, Order3).Steps[^1].Phase,
        Is.EqualTo(Phase.NotFound));
    }
  }
}
