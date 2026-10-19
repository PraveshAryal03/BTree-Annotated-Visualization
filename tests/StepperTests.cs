/**
Desc: Tests for the step-by-step B-tree engine (src/BTreeStepper) used by the
StepVisualizer GUI. Order m = maximum children per node.
*/
using BTreeStepper;

namespace tests
{
  internal static class StepTestHelpers
  {
    public static StepNode? Build(IEnumerable<int> keys, int order = 3)
    {
      var rules = new Rules(order);
      StepNode? tree = null;
      foreach (int k in keys)
        tree = StepAlgorithms.Insert(tree, k, rules).After;
      return tree;
    }

    public static StepNode N(params int[] keys) => new(keys);
    public static StepNode N(int[] keys, params StepNode[] children) => new(keys, children);

    /// <summary>Fail if the tree breaks any B-tree rule.</summary>
    public static void AssertValid(StepNode? tree, Rules rules)
    {
      if (tree is null) return;
      var keys = TreePaths.AllKeys(tree);
      Assert.That(keys, Is.EqualTo(keys.Distinct().OrderBy(k => k).ToList()), "sorted & unique");
      var leafDepths = new HashSet<int>();
      Check(tree, rules, 0, leafDepths, isRoot: true);
      Assert.That(leafDepths, Has.Count.EqualTo(1), "all leaves on the same level");
    }

    private static void Check(StepNode node, Rules rules, int depth, HashSet<int> leafDepths,
      bool isRoot)
    {
      Assert.That(node.Keys.Length, Is.LessThanOrEqualTo(rules.MaxKeys), node.Label());
      Assert.That(node.Keys.Length, Is.GreaterThanOrEqualTo(isRoot ? 1 : rules.MinKeys), node.Label());
      if (node.IsLeaf)
      {
        leafDepths.Add(depth);
        return;
      }
      Assert.That(node.Children.Length, Is.EqualTo(node.Keys.Length + 1));
      foreach (StepNode child in node.Children)
        Check(child, rules, depth + 1, leafDepths, isRoot: false);
    }

    /// <summary>Every highlight in a step must point at something in that step's own tree.</summary>
    public static void AssertStepPathsExist(Step step)
    {
      if (step.Tree is null) return;
      var boxes = TreeLayout.Compute(step.Tree);
      if (step.Focus is not null)
      {
        Assert.That(boxes.ContainsKey(step.Focus), step.Title);
        if (step.CompareIndex is int i)
          Assert.That(i, Is.LessThan(TreePaths.NodeAt(step.Tree, step.Focus).Keys.Length));
      }
      if (step.EdgeTo is not null)
        Assert.That(boxes.ContainsKey(step.EdgeTo), step.Title);
      foreach (Cell cell in step.Marked)
        Assert.That(cell.Index, Is.LessThan(TreePaths.NodeAt(step.Tree, cell.Path).Keys.Length));
      foreach (NodePath warn in step.Warn)
        Assert.That(boxes.ContainsKey(warn), step.Title);
    }
  }

  [TestFixture]
  public class StepperInsertTests
  {
    [Test]
    public void FirstInsertCreatesRoot()
    {
      Operation op = StepAlgorithms.Insert(null, 10, new Rules(3));
      Assert.That(op.After!.SameAs(StepTestHelpers.N(10)));
      Assert.That(op.Steps[^1].Phase, Is.EqualTo(Phase.Done));
    }

    [Test]
    public void Order3SplitsOnTheThirdKey()
    {
      StepNode two = StepTestHelpers.Build(new[] { 10, 20 })!;
      Assert.That(two.SameAs(StepTestHelpers.N(10, 20)));
      Operation op = StepAlgorithms.Insert(two, 30, new Rules(3));
      var expected = StepTestHelpers.N(new[] { 20 }, StepTestHelpers.N(10), StepTestHelpers.N(30));
      Assert.That(op.After!.SameAs(expected), op.After.ToString());
      Assert.That(op.Steps.Any(s => s.Phase == Phase.Split));
    }

    [Test]
    public void Order5SplitsOnTheFifthKey()
    {
      Assert.That(StepTestHelpers.Build(new[] { 1, 2, 3, 4 }, 5)!.SameAs(StepTestHelpers.N(1, 2, 3, 4)));
      Assert.That(StepTestHelpers.Build(new[] { 1, 2, 3, 4, 5 }, 5)!.Keys, Is.EqualTo(new[] { 3 }));
    }

    [Test]
    public void InsertBetweenKeysExplainsDirection()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 40, 20, 60, 80, 70, 10 })!;
      Assert.That(tree.Keys, Is.EqualTo(new[] { 40, 70 }));
      Operation op = StepAlgorithms.Insert(tree, 50, new Rules(3));
      var titles = op.Steps.Select(s => s.Title).ToList();
      Assert.That(titles, Does.Contain("Compare 50 with 40: 50 is bigger"));
      Assert.That(titles, Does.Contain("Compare 50 with 70: 50 is smaller"));
      Step move = op.Steps.First(s => s.Phase == Phase.MoveDown);
      Assert.That(move.Detail, Does.Contain("BETWEEN 40 and 70"));
      Assert.That(move.Focus, Is.EqualTo(NodePath.Of(1)));
      Assert.That(move.EdgeTo, Is.EqualTo(NodePath.Of(1)));
    }

    [Test]
    public void DuplicateInsertChangesNothing()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 5, 10, 15 })!;
      Operation op = StepAlgorithms.Insert(tree, 10, new Rules(3));
      Assert.That(op.After, Is.SameAs(tree));
      Assert.That(op.Steps[^1].Title, Does.Contain("already"));
    }

    [Test]
    public void RootSplitGrowsHeight() =>
      Assert.That(TreePaths.Height(StepTestHelpers.Build(Enumerable.Range(1, 7))), Is.EqualTo(3));

    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    public void RandomInsertsKeepTreeValid(int order)
    {
      var rng = new Random(order);
      var rules = new Rules(order);
      StepNode? tree = null;
      var inserted = new HashSet<int>();
      for (int i = 0; i < 200; i++)
      {
        int k = rng.Next(0, 500);
        Operation op = StepAlgorithms.Insert(tree, k, rules);
        foreach (Step step in op.Steps)
          StepTestHelpers.AssertStepPathsExist(step);
        tree = op.After;
        inserted.Add(k);
        StepTestHelpers.AssertValid(tree, rules);
      }
      Assert.That(TreePaths.AllKeys(tree).ToHashSet().SetEquals(inserted));
    }

    [Test]
    public void RulesRejectBadOrder()
    {
      Assert.Throws<ArgumentOutOfRangeException>(() => new Rules(2));
      Assert.Throws<ArgumentOutOfRangeException>(() => new Rules(8));
    }
  }

  [TestFixture]
  public class StepperDeleteTests
  {
    private static List<Phase> Phases(Operation op) => op.Steps.Select(s => s.Phase).ToList();

    [Test]
    public void DeleteFromEmptyAndMissing()
    {
      Assert.That(StepAlgorithms.Delete(null, 5, new Rules(3)).Steps[^1].Phase, Is.EqualTo(Phase.NotFound));
      StepNode tree = StepTestHelpers.Build(new[] { 10, 20, 30 })!;
      Operation op = StepAlgorithms.Delete(tree, 25, new Rules(3));
      Assert.That(op.After, Is.SameAs(tree));
      Assert.That(op.Steps[^1].Phase, Is.EqualTo(Phase.NotFound));
    }

    [Test]
    public void DeleteLastKeyEmptiesTree() =>
      Assert.That(StepAlgorithms.Delete(StepTestHelpers.N(7), 7, new Rules(3)).After, Is.Null);

    [Test]
    public void BorrowFromRightSibling()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 10, 20, 30, 40 })!; // [20] -> [10] [30|40]
      Operation op = StepAlgorithms.Delete(tree, 10, new Rules(3));
      var expected = StepTestHelpers.N(new[] { 30 }, StepTestHelpers.N(20), StepTestHelpers.N(40));
      Assert.That(op.After!.SameAs(expected), op.After.ToString());
      Assert.That(Phases(op), Does.Contain(Phase.Borrow));
    }

    [Test]
    public void MergeShrinksTree()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 10, 20, 30 })!;
      Operation op = StepAlgorithms.Delete(tree, 10, new Rules(3));
      Assert.That(op.After!.SameAs(StepTestHelpers.N(20, 30)), op.After.ToString());
      Assert.That(Phases(op), Does.Contain(Phase.Merge));
    }

    [Test]
    public void DeleteInternalKeyUsesPredecessor()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 10, 20, 30, 40, 50 })!;
      Operation op = StepAlgorithms.Delete(tree, 40, new Rules(3));
      Assert.That(TreePaths.AllKeys(op.After), Does.Not.Contain(40));
      Assert.That(op.Steps.Any(s => s.Detail.Contains("predecessor")));
    }

    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    public void RandomDeletesKeepTreeValid(int order)
    {
      var rng = new Random(100 + order);
      var rules = new Rules(order);
      List<int> keys = Enumerable.Range(0, 1000).OrderBy(_ => rng.Next()).Take(150).ToList();
      StepNode? tree = StepTestHelpers.Build(keys, order);
      var remaining = keys.ToHashSet();
      foreach (int k in keys.OrderBy(_ => rng.Next()).ToList())
      {
        Operation op = StepAlgorithms.Delete(tree, k, rules);
        foreach (Step step in op.Steps)
          StepTestHelpers.AssertStepPathsExist(step);
        tree = op.After;
        remaining.Remove(k);
        StepTestHelpers.AssertValid(tree, rules);
        Assert.That(TreePaths.AllKeys(tree).ToHashSet().SetEquals(remaining));
      }
      Assert.That(tree, Is.Null);
    }
  }

  [TestFixture]
  public class StepperTimelineTests
  {
    private static Timeline Make(params int[] keys)
    {
      var t = new Timeline(new Rules(3));
      foreach (int k in keys)
        t = t.Add(StepAlgorithms.Insert(t.LatestTree, k, t.Rules));
      return t;
    }

    [Test]
    public void SearchFoundAndNotFound()
    {
      StepNode tree = StepTestHelpers.Build(new[] { 10, 20, 30, 40, 50 })!;
      Assert.That(StepAlgorithms.Search(tree, 30).Steps[^1].Phase, Is.EqualTo(Phase.Found));
      Assert.That(StepAlgorithms.Search(tree, 35).Steps[^1].Phase, Is.EqualTo(Phase.NotFound));
      Assert.That(StepAlgorithms.Search(null, 1).Steps[^1].Phase, Is.EqualTo(Phase.NotFound));
    }

    [Test]
    public void EmptyTimeline()
    {
      var t = new Timeline(new Rules(3));
      Assert.That(t.CurrentStep, Is.Null);
      Assert.That(t.CanGoBack || t.CanGoForward, Is.False);
    }

    [Test]
    public void ForwardAndBackCrossOperations()
    {
      Timeline t = Make(10, 20).GoTo(0, 0);
      int total = t.Operations.Sum(op => op.Steps.Length);
      int seen = 1;
      while (t.CanGoForward) { t = t.Forward(); seen++; }
      Assert.That(seen, Is.EqualTo(total));
      while (t.CanGoBack) { t = t.Back(); seen--; }
      Assert.That((seen, t.OpIndex, t.StepIndex), Is.EqualTo((1, 0, 0)));
    }

    /// <summary>Regression: in the old GUI, inserting after stepping back did nothing.</summary>
    [Test]
    public void NewOperationAfterGoingBackUsesLatestTree()
    {
      Timeline t = Make(10, 20, 30).GoTo(0, 0);
      t = t.Add(StepAlgorithms.Insert(t.LatestTree, 40, t.Rules));
      Assert.That((t.OpIndex, t.StepIndex, t.Operations.Length), Is.EqualTo((3, 0, 4)));
      Assert.That(t.CurrentOperation!.Before, Is.SameAs(t.Operations[2].After));
    }

    [Test]
    public void GoToValidatesAndJumps()
    {
      Timeline t = Make(1);
      Assert.Throws<ArgumentOutOfRangeException>(() => t.GoTo(5, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => t.GoTo(0, 99));
      Timeline end = t.ToOperationEnd();
      Assert.That(end.StepIndex, Is.EqualTo(end.CurrentOperation!.Steps.Length - 1));
      Assert.That(end.ToOperationStart().StepIndex, Is.EqualTo(0));
    }

    [TestCase("50", new[] { 50 })]
    [TestCase("10, 20 30", new[] { 10, 20, 30 })]
    [TestCase("  7;8 ", new[] { 7, 8 })]
    public void ParserAcceptsValidInput(string text, int[] expected) =>
      Assert.That(KeyParser.Parse(text), Is.EqualTo(expected));

    [TestCase("", "Type a number")]
    [TestCase("abc", "not a whole number")]
    [TestCase("1.5", "not a whole number")]
    [TestCase("-3", "out of range")]
    [TestCase("1000", "out of range")]
    [TestCase("99999999999", "not a whole number")]
    public void ParserRejectsBadInput(string text, string message)
    {
      var error = Assert.Throws<FormatException>(() => KeyParser.Parse(text));
      Assert.That(error!.Message, Does.Contain(message));
    }

    [Test]
    public void LayoutChildrenDoNotOverlap()
    {
      var tree = StepTestHelpers.N(new[] { 20, 40 },
        StepTestHelpers.N(10), StepTestHelpers.N(30), StepTestHelpers.N(50, 60));
      var boxes = TreeLayout.Compute(tree);
      for (int i = 0; i < 2; i++)
      {
        NodeBox a = boxes[NodePath.Of(i)], b = boxes[NodePath.Of(i + 1)];
        Assert.That(a.X + a.Width + TreeLayout.SiblingGap, Is.LessThanOrEqualTo(b.X + 0.001f));
      }
      Assert.That(TreeLayout.Compute(null), Is.Empty);
    }
  }
}
