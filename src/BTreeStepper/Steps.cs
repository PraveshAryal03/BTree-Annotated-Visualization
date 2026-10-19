using System.Collections.Immutable;

namespace BTreeStepper
{
  public enum Phase
  {
    Start, Compare, MoveDown, Insert, Split, Remove, Borrow, Merge, Check,
    Found, NotFound, Done, FollowLink
  }

  public enum TreeKind
  {
    BTree,
    /// <summary>All keys live in linked leaves; internal keys are signpost copies.</summary>
    BPlusTree,
  }

  /// <summary>Tree rules for a given order m (maximum children per node).</summary>
  public sealed record Rules
  {
    public const int MinOrder = 3;
    public const int MaxOrder = 7;

    public int Order { get; }
    public TreeKind Kind { get; }

    public Rules(int order, TreeKind kind = TreeKind.BTree)
    {
      if (order < MinOrder || order > MaxOrder)
        throw new ArgumentOutOfRangeException(nameof(order),
          $"Order must be between {MinOrder} and {MaxOrder}.");
      Order = order;
      Kind = kind;
    }

    public bool IsBPlus => Kind == TreeKind.BPlusTree;

    public string TreeName => IsBPlus ? "B+ tree" : "B-tree";

    public int MaxKeys => Order - 1;

    /// <summary>Minimum keys for every node except the root.</summary>
    public int MinKeys => (Order + 1) / 2 - 1;

    public string Summary()
    {
      string basics =
        $"{(IsBPlus ? "B+ tree" : "B-tree")}, order {Order}: each node has at most {Order} " +
        $"children and at most {MaxKeys} keys. Every node except the root needs at least " +
        $"{MinKeys} key{(MinKeys == 1 ? "" : "s")}. All leaves sit on the same level.";
      return IsBPlus
        ? basics + " Every key is stored in a leaf; keys in the upper nodes are only " +
          "signposts (copies), and the leaves are linked left to right."
        : basics;
    }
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
    /// <summary>B+ tree leaf we just reached by following a leaf link.</summary>
    public NodePath? LinkTo { get; init; }
    /// <summary>Keys that were just added, moved or collected.</summary>
    public ImmutableArray<Cell> Marked { get; init; } = ImmutableArray<Cell>.Empty;
    /// <summary>Nodes that break a rule right now.</summary>
    public ImmutableArray<NodePath> Warn { get; init; } = ImmutableArray<NodePath>.Empty;
  }

  public sealed record Operation(string Kind, int Key, StepNode? Before, StepNode? After,
    ImmutableArray<Step> Steps)
  {
    /// <summary>Upper end for range operations.</summary>
    public int? KeyEnd { get; init; }

    public string Name => KeyEnd is int end
      ? $"{Capitalize(Kind)} {Key}–{end}"
      : $"{Capitalize(Kind)} {Key}";

    internal static string Capitalize(string text) => char.ToUpper(text[0]) + text[1..];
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
      Add(new Step(after, Phase.Done, $"{Operation.Capitalize(kind)} {key} is complete",
        $"The tree now follows every {rules.TreeName} rule. {rules.Summary()}")
      { Focus = after is null ? null : NodePath.Root });
      return new Operation(kind, key, before, after, Freeze());
    }
  }
}
