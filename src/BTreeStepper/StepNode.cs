using System.Collections.Immutable;

namespace BTreeStepper
{
  /// <summary>
  /// Immutable B-tree node. Every change builds a new tree, so each recorded
  /// step can safely keep its own snapshot.
  /// </summary>
  public sealed class StepNode
  {
    public ImmutableArray<int> Keys { get; }
    public ImmutableArray<StepNode> Children { get; }

    public StepNode(IEnumerable<int> keys, IEnumerable<StepNode>? children = null)
    {
      Keys = keys.ToImmutableArray();
      Children = children?.ToImmutableArray() ?? ImmutableArray<StepNode>.Empty;
    }

    public bool IsLeaf => Children.IsEmpty;

    /// <summary>Human-friendly name for narration, e.g. "[40 | 60]".</summary>
    public string Label() =>
      Keys.IsEmpty ? "[ empty ]" : "[" + string.Join(" | ", Keys) + "]";

    /// <summary>Structural equality: same keys and same children, recursively.</summary>
    public bool SameAs(StepNode? other)
    {
      if (other is null || !Keys.SequenceEqual(other.Keys)
          || Children.Length != other.Children.Length)
        return false;
      for (int i = 0; i < Children.Length; i++)
        if (!Children[i].SameAs(other.Children[i]))
          return false;
      return true;
    }

    public override string ToString() =>
      IsLeaf ? Label() : Label() + "(" + string.Join(" ", Children) + ")";
  }

  /// <summary>
  /// Route from the root to a node: the child index taken at each level.
  /// The root is the empty path.
  /// </summary>
  public sealed class NodePath : IEquatable<NodePath>
  {
    public static readonly NodePath Root = new(ImmutableArray<int>.Empty);

    public ImmutableArray<int> Indexes { get; }

    private NodePath(ImmutableArray<int> indexes) => Indexes = indexes;

    public static NodePath Of(params int[] indexes) => new(indexes.ToImmutableArray());

    public bool IsRoot => Indexes.IsEmpty;
    public int Depth => Indexes.Length;
    public int Last => Indexes[^1];
    public NodePath Parent => new(Indexes.RemoveAt(Indexes.Length - 1));
    public NodePath Child(int index) => new(Indexes.Add(index));

    public bool Equals(NodePath? other) =>
      other is not null && Indexes.SequenceEqual(other.Indexes);

    public override bool Equals(object? obj) => Equals(obj as NodePath);

    public override int GetHashCode()
    {
      var hash = new HashCode();
      foreach (int i in Indexes)
        hash.Add(i);
      return hash.ToHashCode();
    }

    public override string ToString() => "(" + string.Join(",", Indexes) + ")";
  }

  public static class TreePaths
  {
    public static StepNode NodeAt(StepNode root, NodePath path)
    {
      StepNode node = root;
      foreach (int index in path.Indexes)
        node = node.Children[index];
      return node;
    }

    /// <summary>Return a new tree where the node at <paramref name="path"/> is replaced.</summary>
    public static StepNode ReplaceAt(StepNode root, NodePath path, StepNode newNode) =>
      ReplaceAt(root, path.Indexes, 0, newNode);

    private static StepNode ReplaceAt(StepNode node, ImmutableArray<int> path, int depth,
      StepNode newNode)
    {
      if (depth == path.Length)
        return newNode;
      int index = path[depth];
      StepNode child = ReplaceAt(node.Children[index], path, depth + 1, newNode);
      return new StepNode(node.Keys, node.Children.SetItem(index, child));
    }

    /// <summary>In-order traversal: the keys in sorted order for a valid B-tree.</summary>
    public static List<int> AllKeys(StepNode? root)
    {
      var result = new List<int>();
      Collect(root, result);
      return result;
    }

    private static void Collect(StepNode? node, List<int> result)
    {
      if (node is null)
        return;
      for (int i = 0; i < node.Keys.Length; i++)
      {
        if (!node.IsLeaf)
          Collect(node.Children[i], result);
        result.Add(node.Keys[i]);
      }
      if (!node.IsLeaf)
        Collect(node.Children[^1], result);
    }

    public static int Height(StepNode? root) =>
      root is null ? 0 : 1 + (root.IsLeaf ? 0 : Height(root.Children[0]));
  }
}
