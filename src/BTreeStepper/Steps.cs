using System.Collections.Immutable;

namespace BTreeStepper
{
  public enum Phase
  {
    Start, Compare, MoveDown, Insert, Split, Remove, Borrow, Merge, Check,
    Found, NotFound, Done
  }

  /// <summary>B-tree rules for a given order m (maximum children per node).</summary>
  public sealed record Rules
  {
    public const int MinOrder = 3;
    public const int MaxOrder = 7;

    public int Order { get; }

    public Rules(int order)
    {
      if (order < MinOrder || order > MaxOrder)
        throw new ArgumentOutOfRangeException(nameof(order),
          $"Order must be between {MinOrder} and {MaxOrder}.");
      Order = order;
    }

    public int MaxKeys => Order - 1;

    /// <summary>Minimum keys for every node except the root.</summary>
    public int MinKeys => (Order + 1) / 2 - 1;

    public string Summary() =>
      $"Order {Order}: each node has at most {Order} children and at most {MaxKeys} keys. " +
      $"Every node except the root needs at least {MinKeys} key{(MinKeys == 1 ? "" : "s")}. " +
      "All leaves sit on the same level.";
  }

  /// <summary>A key cell: which node, and which key inside it.</summary>
  public sealed record Cell(NodePath Path, int Index);

  /// <summary>One click of the "Next step" button.</summary>
  public sealed record Step(StepNode? Tree, Phase Phase, string Title, string Detail)
  {
    /// <summary>Node the "working here" arrow points at.</summary>
    public NodePath? Focus { get; init; }
    /// <summary>Key cell inside <see cref="Focus"/> being compared.</summary>
    public int? CompareIndex { get; init; }
    /// <summary>Child we just moved down to; its edge is highlighted.</summary>
    public NodePath? EdgeTo { get; init; }
    /// <summary>Keys that were just added or moved.</summary>
    public ImmutableArray<Cell> Marked { get; init; } = ImmutableArray<Cell>.Empty;
    /// <summary>Nodes that break a rule right now.</summary>
    public ImmutableArray<NodePath> Warn { get; init; } = ImmutableArray<NodePath>.Empty;
  }

  public sealed record Operation(string Kind, int Key, StepNode? Before, StepNode? After,
    ImmutableArray<Step> Steps)
  {
    public string Name => char.ToUpper(Kind[0]) + Kind[1..] + " " + Key;
  }

  /// <summary>Collects steps while an algorithm runs, then freezes them.</summary>
  public sealed class Recorder
  {
    private readonly ImmutableArray<Step>.Builder _steps = ImmutableArray.CreateBuilder<Step>();

    public void Add(Step step) => _steps.Add(step);

    public ImmutableArray<Step> Freeze() => _steps.ToImmutable();

    /// <summary>Add the closing step and package the recorded steps.</summary>
    public Operation Finish(string kind, int key, StepNode? before, StepNode? after, Rules rules)
    {
      string name = char.ToUpper(kind[0]) + kind[1..];
      Add(new Step(after, Phase.Done, $"{name} {key} is complete",
        $"The tree now follows every B-tree rule. {rules.Summary()}")
      { Focus = after is null ? null : NodePath.Root });
      return new Operation(kind, key, before, after, Freeze());
    }
  }
}
