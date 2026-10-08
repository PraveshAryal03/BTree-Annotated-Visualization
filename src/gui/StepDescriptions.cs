namespace B_TreeVisualizationGUI
{
  /// <summary>
  /// Plain-English, step-by-step explanations shown in the annotation panel
  /// while an operation animates. Kept in its own file so that multiple
  /// developers can add annotation text without editing the shared
  /// <c>ProcessFeedback</c> switch in <see cref="Form1"/> line-for-line,
  /// which is the file everyone's deletion/insertion/search work already
  /// touches.
  /// </summary>
  /// <remarks>
  /// Every method here corresponds to one <c>NodeStatus</c> case in
  /// <see cref="Form1.ProcessFeedback"/>. Where a status is emitted by both
  /// the B-Tree and B+Tree engines but the two structures behave
  /// differently at that step, the method takes an <c>isBPlus</c> flag and
  /// branches its wording accordingly rather than describing one structure
  /// as if it were the other.
  /// </remarks>
  internal static class StepDescriptions
  {
    // ---------------------------------------------------------------
    // Shared start-of-operation cases
    // ---------------------------------------------------------------

    /// <summary>B+Tree only: fires once at the very start of Delete(key).</summary>
    internal static string Delete(int key)
    {
      return $"Starting deletion of key {key}.\n\n" +
        "In a B+Tree every real key lives in a leaf, and internal nodes only " +
        "hold copies used for routing. So deleting always means walking down " +
        "to the leaf that holds this key, removing it there, and then " +
        "checking whether that leaf (and its ancestors) still satisfy the " +
        "minimum-occupancy rule.";
    }

    /// <summary>
    /// B-Tree only: fires for both a single delete (via Delete -> DeleteRange(key, key+1))
    /// and a genuine ranged delete.
    /// </summary>
    internal static string DeleteRangeStart(int startKey, int endKey, bool isSingleKey)
    {
      if (isSingleKey)
      {
        return $"Starting deletion of key {startKey}.\n\n" +
          "Unlike insertion, a B-tree delete can target a key stored in ANY " +
          "node, not just a leaf, because B-tree nodes hold real data at " +
          "every level. We first search down for the key, then remove it " +
          "however the node it's found in requires. Removing a key can leave " +
          "a node with fewer than the minimum t - 1 keys, which triggers a " +
          "repair (borrowing from a sibling or merging with one) to restore " +
          "the B-tree invariant.";
      }
      return $"Starting deletion of the range [{startKey}, {endKey}).\n\n" +
        "We repeat the single-key delete procedure for every key in the " +
        "range, in order, then check the root once more at the end in case " +
        "several deletions in a row left it empty.";
    }

    // ---------------------------------------------------------------
    // DSearching (shared)
    // ---------------------------------------------------------------

    internal static string DSearching(long nodeId, int key, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Checking node {nodeId}.\n\n" +
          $"We compare key {key} against this node's keys to choose which " +
          "child pointer to follow. Because every real key lives in a leaf " +
          "in a B+Tree, this node's own keys are just signposts — we never " +
          "delete anything from here directly, even if this node happens to " +
          "list a copy of the key we're removing.";
      }
      return $"Checking node {nodeId}.\n\n" +
        $"We compare key {key} against this node's keys. If this node is a " +
        "leaf, deletion happens right here if the key is present. If it's " +
        "an internal node and the key is one of its own keys, deletion " +
        "can't happen in place — an internal key separates two subtrees, so " +
        "removing it directly would break the tree's structure. Instead we " +
        "have to pull in a replacement from below (see 'Forfeit').";
    }

    // ---------------------------------------------------------------
    // Deleted (shared)
    // ---------------------------------------------------------------

    internal static string DeletedNotFound(bool isBPlus)
    {
      return "Key not found.\n\n" +
        "We reached a leaf and searched it, but the key isn't there. " +
        (isBPlus
          ? "Since every real key in a B+Tree lives in some leaf, reaching " +
            "the bottom without a match means the key was never in the tree."
          : "The key is not in this tree.");
    }

    internal static string Deleted(long nodeId, int[] keys, int numKeys, bool isBPlus)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      if (isBPlus)
      {
        return $"Key removed from leaf {nodeId}.\n\n" +
          $"The leaf now holds {numKeys} key(s): [{kRemaining}]. Because " +
          "B+Tree leaves are linked to their neighbors for fast range scans, " +
          "removing a key here never touches those links — only the key/value " +
          "pair itself is gone. If the leaf now holds fewer than the minimum " +
          "number of keys, a borrow or merge with a sibling repairs it.";
      }
      return $"Key removed from node {nodeId}.\n\n" +
        $"The node now holds {numKeys} key(s): [{kRemaining}]. If this drops " +
        "the node below the minimum of t - 1 keys, the tree is temporarily " +
        "out of balance and the next steps repair it by borrowing from a " +
        "sibling (underflow) or merging with one.";
    }

    // ---------------------------------------------------------------
    // B-Tree-only cases
    // ---------------------------------------------------------------

    internal static string FSearching(long nodeId)
    {
      return $"Descending into node {nodeId} to find the rightmost leaf.\n\n" +
        "We're deleting a key that lived in an internal node, so we can't " +
        "just remove it — an internal key still separates its two child " +
        "subtrees. Instead we walk down the left child's rightmost path to " +
        "find the in-order predecessor: the largest key smaller than the " +
        "one we're deleting. That predecessor is safe to move up because it " +
        "already sits between the same two subtrees.";
    }

    internal static string Forfeit(long nodeId, int[] keys, int numKeys, bool foundReplacement)
    {
      if (!foundReplacement)
      {
        return "Couldn't retrieve a replacement key because the node was empty.\n\n" +
          "This shouldn't normally happen in a valid B-tree; it usually " +
          "means the underflow repair for this subtree hasn't run yet.";
      }
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      return $"Node {nodeId} forfeits its largest key to become the replacement.\n\n" +
        $"That key is lifted out and will take the place of the key we're " +
        $"deleting from the internal node above. Node {nodeId} now holds " +
        $"{numKeys} key(s): [{kRemaining}]. Taking the predecessor from a " +
        "leaf (rather than editing an internal node in place) keeps every " +
        "leaf at the same depth, which is what keeps the tree balanced.";
    }

    internal static string MergeParent(long nodeId, int[] keys, int numKeys)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      return $"Updating parent node {nodeId} after the merge below it.\n\n" +
        $"A merge just combined two of this node's children into one, so " +
        "the separator key between them — and the pointer to the child that " +
        $"no longer exists — are removed. Node {nodeId} now holds " +
        $"{numKeys} key(s): [{kRemaining}]. If this drops the parent below " +
        "the minimum, the same underflow repair cascades one level higher.";
    }

    internal static string DeletedRangeNothing()
    {
      return "Nothing to delete in this node.\n\n" +
        "None of the keys in the requested range were present here, so this " +
        "node is left unchanged.";
    }

    internal static string DeletedRangeSuccess(long nodeId, int[] keys, int numKeys)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      return $"Key(s) removed from node {nodeId}.\n\n" +
        $"The node now holds {numKeys} key(s): [{kRemaining}]. Every " +
        "matching key in the requested range was deleted from this node in " +
        "one pass.";
    }

    internal static string Restoration(long nodeId)
    {
      return $"Restoring the B-tree invariant starting at node {nodeId}.\n\n" +
        "After a range of keys was removed, one or more nodes may be below " +
        "the minimum key count. We walk back up the affected path, borrowing " +
        "from siblings or merging where needed, until every node satisfies " +
        "the invariant again.";
    }

    // ---------------------------------------------------------------
    // B+Tree-only case
    // ---------------------------------------------------------------

    internal static string UpdateKeyValues(long nodeId, int[] keys, int numKeys)
    {
      string kCurrent = Form1.FormatKeys(keys, numKeys);
      return $"Refreshing the separator keys in node {nodeId}.\n\n" +
        $"Node {nodeId} now lists [{kCurrent}] as its routing keys. In a " +
        "B+Tree, an internal node's keys are only copies used to decide " +
        "which child to search — they aren't real data. When the smallest " +
        "key in a child leaf changes (because a key was deleted or moved " +
        "during a borrow/merge), the copy stored up here has to be updated " +
        "to match, or lookups for that range would go down the wrong path.";
    }

    // ---------------------------------------------------------------
    // Merge / MergeRoot (shared) — three distinct narratives
    // ---------------------------------------------------------------

    internal static string Merge(long nodeId, long siblingId, int[] siblingKeys, bool isBPlus)
    {
      string sKeys = string.Join(", ", siblingKeys);
      if (isBPlus)
      {
        return $"Node {nodeId} merges with sibling {siblingId}.\n\n" +
          $"Sibling {siblingId} held [{sKeys}] and didn't have enough spare " +
          "keys to lend, so instead of borrowing, the two nodes combine into " +
          $"one. If these are leaves, node {nodeId} also inherits the " +
          "sibling's link to the next leaf, so range scans still work " +
          "correctly across the merged node.";
      }
      return $"Node {nodeId} merges with sibling {siblingId}.\n\n" +
        $"Sibling {siblingId} held [{sKeys}] and couldn't spare a key to " +
        "lend, so instead of borrowing, the separator key from the parent " +
        "drops down and both nodes' keys combine into one node. This is the " +
        "opposite of a split: where a split happens on overflow, a merge " +
        "happens on underflow, and both preserve the rule that every leaf " +
        "sits at the same depth.";
    }

    internal static string MergeCollapsesRoot(long nodeId, long siblingId)
    {
      return $"Node {nodeId} merges with sibling {siblingId}, and the root shrinks.\n\n" +
        "The sibling being absorbed here was the root's only other child. " +
        $"Once they combine into node {nodeId}, the old root has nothing " +
        "left to route between, so it's discarded and this merged node " +
        "becomes the new root one level down. Shrinking height only ever " +
        "happens at the root, which is exactly what keeps every remaining " +
        "leaf at an equal distance from it.";
    }

    internal static string MergeRoot(long nodeId, int[] keys, int numKeys, bool isBPlus)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      string structure = isBPlus ? "B+Tree" : "B-tree";
      return $"The old root is discarded; node {nodeId} is promoted to be the new root.\n\n" +
        $"Repeated merges emptied the previous root down to nothing but a " +
        $"single child, so that child — holding [{kRemaining}] — takes over " +
        $"as root. Shrinking the root is the only way a {structure} loses " +
        "height, and because it only happens at the very top, every leaf " +
        "stays at the same depth from the (new) root.";
    }

    // ---------------------------------------------------------------
    // UnderFlow (shared)
    // ---------------------------------------------------------------

    internal static string UnderFlow(long nodeId, int[] keys, int numKeys, long siblingId, int[] siblingKeys, int siblingNumKeys, bool isBPlus)
    {
      string kNode = Form1.FormatKeys(keys, numKeys);
      string kSibling = Form1.FormatKeys(siblingKeys, siblingNumKeys);
      string suffix = isBPlus
        ? " In a B+Tree this rotation also keeps the leaf-level links intact, so range scans are unaffected."
        : "";
      return $"Node {nodeId} was under the minimum, so it borrows from sibling {siblingId}.\n\n" +
        $"Node {nodeId} now holds [{kNode}] and sibling {siblingId} now holds " +
        $"[{kSibling}]. Borrowing (a rotation through the parent's separator " +
        "key) is tried before merging because it fixes the underflow while " +
        "moving only one key, rather than combining two nodes into one." + suffix;
    }
  }
}
