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
    // Node labels
    // ---------------------------------------------------------------

    // Engine node IDs are large random numbers (e.g. 639252750414334555)
    // that mean nothing to a student, so narration refers to nodes by a
    // short label numbered in the order the nodes first appear.
    private static readonly Dictionary<long, int> _nodeLabels = new();

    /// <summary>Short, student-facing label for an engine node ID, e.g. "#3".</summary>
    internal static string NodeLabel(long nodeId)
    {
      if (!_nodeLabels.TryGetValue(nodeId, out int number))
      {
        number = _nodeLabels.Count + 1;
        _nodeLabels[nodeId] = number;
      }
      return $"#{number}";
    }

    /// <summary>Restarts numbering at #1. Call whenever a new tree is created.</summary>
    internal static void ResetNodeLabels()
    {
      _nodeLabels.Clear();
    }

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
        return $"Checking node {NodeLabel(nodeId)}.\n\n" +
          $"We compare key {key} against this node's keys to choose which " +
          "child pointer to follow. Because every real key lives in a leaf " +
          "in a B+Tree, this node's own keys are just signposts — we never " +
          "delete anything from here directly, even if this node happens to " +
          "list a copy of the key we're removing.";
      }
      return $"Checking node {NodeLabel(nodeId)}.\n\n" +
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
        return $"Key removed from leaf {NodeLabel(nodeId)}.\n\n" +
          $"The leaf now holds {numKeys} key(s): [{kRemaining}]. Because " +
          "B+Tree leaves are linked to their neighbors for fast range scans, " +
          "removing a key here never touches those links — only the key/value " +
          "pair itself is gone. If the leaf now holds fewer than the minimum " +
          "number of keys, a borrow or merge with a sibling repairs it.";
      }
      return $"Key removed from node {NodeLabel(nodeId)}.\n\n" +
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
      return $"Descending into node {NodeLabel(nodeId)} to find the rightmost leaf.\n\n" +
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
      return $"Node {NodeLabel(nodeId)} forfeits its largest key to become the replacement.\n\n" +
        $"That key is lifted out and will take the place of the key we're " +
        $"deleting from the internal node above. Node {NodeLabel(nodeId)} now holds " +
        $"{numKeys} key(s): [{kRemaining}]. Taking the predecessor from a " +
        "leaf (rather than editing an internal node in place) keeps every " +
        "leaf at the same depth, which is what keeps the tree balanced.";
    }

    internal static string MergeParent(long nodeId, int[] keys, int numKeys)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      return $"Updating parent node {NodeLabel(nodeId)} after the merge below it.\n\n" +
        $"A merge just combined two of this node's children into one, so " +
        "the separator key between them — and the pointer to the child that " +
        $"no longer exists — are removed. Node {NodeLabel(nodeId)} now holds " +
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
      return $"Key(s) removed from node {NodeLabel(nodeId)}.\n\n" +
        $"The node now holds {numKeys} key(s): [{kRemaining}]. Every " +
        "matching key in the requested range was deleted from this node in " +
        "one pass.";
    }

    internal static string Restoration(long nodeId)
    {
      return $"Restoring the B-tree invariant starting at node {NodeLabel(nodeId)}.\n\n" +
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
      return $"Refreshing the separator keys in node {NodeLabel(nodeId)}.\n\n" +
        $"Node {NodeLabel(nodeId)} now lists [{kCurrent}] as its routing keys. In a " +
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
        return $"Node {NodeLabel(nodeId)} merges with sibling {NodeLabel(siblingId)}.\n\n" +
          $"Sibling {NodeLabel(siblingId)} held [{sKeys}] and didn't have enough spare " +
          "keys to lend, so instead of borrowing, the two nodes combine into " +
          $"one. If these are leaves, node {NodeLabel(nodeId)} also inherits the " +
          "sibling's link to the next leaf, so range scans still work " +
          "correctly across the merged node.";
      }
      return $"Node {NodeLabel(nodeId)} merges with sibling {NodeLabel(siblingId)}.\n\n" +
        $"Sibling {NodeLabel(siblingId)} held [{sKeys}] and couldn't spare a key to " +
        "lend, so instead of borrowing, the separator key from the parent " +
        "drops down and both nodes' keys combine into one node. This is the " +
        "opposite of a split: where a split happens on overflow, a merge " +
        "happens on underflow, and both preserve the rule that every leaf " +
        "sits at the same depth.";
    }

    internal static string MergeCollapsesRoot(long nodeId, long siblingId)
    {
      return $"Node {NodeLabel(nodeId)} merges with sibling {NodeLabel(siblingId)}, and the root shrinks.\n\n" +
        "The sibling being absorbed here was the root's only other child. " +
        $"Once they combine into node {NodeLabel(nodeId)}, the old root has nothing " +
        "left to route between, so it's discarded and this merged node " +
        "becomes the new root one level down. Shrinking height only ever " +
        "happens at the root, which is exactly what keeps every remaining " +
        "leaf at an equal distance from it.";
    }

    internal static string MergeRoot(long nodeId, int[] keys, int numKeys, bool isBPlus)
    {
      string kRemaining = Form1.FormatKeys(keys, numKeys);
      string structure = isBPlus ? "B+Tree" : "B-tree";
      return $"The old root is discarded; node {NodeLabel(nodeId)} is promoted to be the new root.\n\n" +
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
      return $"Node {NodeLabel(nodeId)} was under the minimum, so it borrows from sibling {NodeLabel(siblingId)}.\n\n" +
        $"Node {NodeLabel(nodeId)} now holds [{kNode}] and sibling {NodeLabel(siblingId)} now holds " +
        $"[{kSibling}]. Borrowing (a rotation through the parent's separator " +
        "key) is tried before merging because it fixes the underflow while " +
        "moving only one key, rather than combining two nodes into one." + suffix;
    }

    // ---------------------------------------------------------------
    // NodeDeleted (shared)
    // ---------------------------------------------------------------

    /// <summary>
    /// Fires when an emptied node is unlinked from its parent and discarded.
    /// </summary>
    internal static string NodeDeleted(long nodeId, long parentId, bool isBPlus)
    {
      string structure = isBPlus ? "B+Tree" : "B-tree";
      string extra = isBPlus
        ? " If this was a leaf, its neighbours' sibling links are re-pointed " +
          "around it so a range scan can still walk the leaf level without " +
          "falling off."
        : "";
      return $"Node {NodeLabel(nodeId)} is now empty and is removed from the tree.\n\n" +
        $"A merge moved this node's remaining keys into a sibling, so nothing " +
        $"is left here. The empty node is unlinked from parent {NodeLabel(parentId)} and " +
        $"discarded, which is how a {structure} reclaims space as keys are " +
        $"deleted. No key is lost in the process — they all now live in the " +
        $"node it merged into.{extra}";
    }

    // ---------------------------------------------------------------
    // Insertion
    // ---------------------------------------------------------------

    /// <summary>Fires once at the start of an insert.</summary>
    internal static string InsertStart(int key, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Starting insertion of key {key}.\n\n" +
          "In a B+Tree every record lives in a leaf, and the internal nodes " +
          "hold only routing copies. So insertion always begins at the root " +
          $"and walks down to a leaf, comparing {key} against each node's " +
          "keys to pick a child pointer. All leaves sit at the same depth, " +
          "and the insert must not change that.";
      }
      return $"Starting insertion of key {key}.\n\n" +
        "Every B-tree insertion begins at the root and walks down to a " +
        "leaf, because a new key is always first placed in a leaf and every " +
        $"leaf must sit at the same depth. As we descend we compare {key} " +
        "against the keys in each node to choose which child pointer to follow.";
    }

    /// <summary>Fires for each node visited on the way down to the target leaf.</summary>
    internal static string ISearching(long nodeId, int key, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Descending into node {NodeLabel(nodeId)}.\n\n" +
          $"We compare key {key} against this node's keys to choose a child " +
          "pointer. If this node is internal, its keys are only signposts — " +
          "a copy of a key that really lives further down — so we never stop " +
          "here. The insert only finishes when we reach a leaf.";
      }
      return $"Descending into node {NodeLabel(nodeId)}.\n\n" +
        $"We scan this node's keys to decide where key {key} belongs. If " +
        "this node is a leaf, this is where the key will go. If it is an " +
        "internal node, we follow the correct child pointer downward. Note " +
        "that we never drop the key into an internal node during the " +
        "descent; insertion always lands in a leaf.";
    }

    /// <summary>Fires once the key has been placed into its leaf.</summary>
    internal static string Inserted(long nodeId, int key, int[] keys, int numKeys, bool isFirstNode, bool isBPlus)
    {
      string kLeaf = Form1.FormatKeys(keys, numKeys);
      string text = $"Key {key} placed into leaf {NodeLabel(nodeId)}.\n\n" +
        $"The leaf now holds {numKeys} key(s): [{kLeaf}]. Keys inside a node " +
        "are kept in sorted order, so the new key is slid into its correct " +
        "position rather than appended.";
      if (isBPlus)
      {
        text += " In a B+Tree this leaf is where the actual record lives; " +
          "any copy of this key that later appears in an internal node is " +
          "only a separator pointing back down here.";
      }
      if (isFirstNode)
        text += "\n\nThis is the tree's very first node, so it also becomes the root.";
      return text;
    }

    /// <summary>Fires when a node has exceeded 2t - 1 keys and must be split.</summary>
    internal static string Split(long nodeId, bool isLeaf, bool isBPlus)
    {
      string head = $"Node {NodeLabel(nodeId)} has overflowed.\n\n" +
        "It now holds more than the maximum a node may contain (2t - 1 keys " +
        "for minimum degree t), which breaks the tree's invariant. ";

      string repair;
      if (isBPlus && isLeaf)
      {
        repair = "To repair it we split this leaf into TWO leaves and copy " +
          "the first key of the new right-hand leaf up into the parent as a " +
          "separator. Note the word copy: in a B+Tree leaf split the " +
          "separator key stays in the leaf as well, which is why the same " +
          "key can appear in two places in the tree at once.";
      }
      else if (isBPlus)
      {
        repair = "This is an internal node, so we split it into TWO and move " +
          "its middle (median) key up into the parent. Unlike a leaf split, " +
          "the median is moved rather than copied — internal nodes only " +
          "route, so no record is lost by removing it here.";
      }
      else
      {
        repair = "To repair it we split the node into TWO and push its " +
          "middle (median) key up into the parent. The median moves out of " +
          "this node entirely; in a B-tree each key is stored exactly once.";
      }

      return head + repair +
        "\n\nSplitting instead of letting a node grow without bound is " +
        "exactly what keeps every root-to-leaf path the same length, which " +
        "is what 'balanced' means here.\n\nThis implementation uses the " +
        "classic one-into-two split. B*Trees instead try to redistribute " +
        "keys into a sibling first and only split two full nodes into three " +
        "when that fails, which keeps nodes fuller.";
    }

    /// <summary>Fires for the original node after a split: it keeps the lower half.</summary>
    internal static string SplitResultLower(long nodeId, int[] keys, int numKeys, bool isLeaf, bool isBPlus)
    {
      string kNode = Form1.FormatKeys(keys, numKeys);
      string tail = (isBPlus && isLeaf)
        ? "The upper half of the keys moves into a brand-new sibling leaf, " +
          "and a copy of that sibling's first key goes up to the parent as a " +
          "separator."
        : "The median has been lifted out to act as a separator in the " +
          "parent, and the upper half of the keys moves into a brand-new " +
          "sibling node.";
      return $"The overflowing node {NodeLabel(nodeId)} keeps the lower half of its " +
        $"keys: [{kNode}] ({numKeys} keys).\n\n" + tail;
    }

    /// <summary>Fires for the new sibling created by a split: it takes the upper half.</summary>
    internal static string SplitResultSibling(long nodeId, int[] keys, int numKeys, bool isLeaf, bool isBPlus)
    {
      string kNode = Form1.FormatKeys(keys, numKeys);
      string structure = isBPlus ? "B+Tree" : "B-tree";
      string tail = (isBPlus && isLeaf)
        ? $"Both leaves remain valid {structure} leaves, each at least half " +
          "full, and the leaf-level sibling links are re-stitched so a range " +
          "scan can still walk straight across the bottom of the tree."
        : $"Both halves remain valid {structure} nodes, each with at least " +
          "t - 1 keys, so the invariant holds on both sides of the split.";
      return $"A new sibling node {NodeLabel(nodeId)} is created for the upper half of " +
        $"the keys: [{kNode}] ({numKeys} keys).\n\n" + tail;
    }

    /// <summary>Fires when a promoted key is absorbed by an existing parent.</summary>
    internal static string SplitInsert(long nodeId, int[] keys, int numKeys, bool isBPlus)
    {
      string kParent = Form1.FormatKeys(keys, numKeys);
      string origin = isBPlus
        ? "The separator that came up from the split below"
        : "The promoted median key";
      return $"{origin} rises into parent node {NodeLabel(nodeId)}.\n\n" +
        $"The parent now holds {numKeys} key(s): [{kParent}]. It gains one " +
        "key and one child pointer. If this pushes the parent past its own " +
        "limit, the parent will split too, and this can cascade upward all " +
        "the way to the root.";
    }

    /// <summary>Fires when a split propagates past the old root and a new root is made.</summary>
    internal static string NewRoot(long nodeId, int[] keys, int numKeys, bool isBPlus)
    {
      string kRoot = Form1.FormatKeys(keys, numKeys);
      string structure = isBPlus ? "B+Tree" : "B-tree";
      return $"The split reached the root, so a new root node {NodeLabel(nodeId)} is " +
        $"created holding just the promoted separator: [{kRoot}].\n\n" +
        $"Growing a new root is the ONLY way a {structure} gains height, and " +
        "because it happens at the very top, all leaves still end up the " +
        "same distance from the root. The tree just got one level taller " +
        "while staying perfectly balanced.";
    }

    /// <summary>Fires for each child re-parented under a newly created root.</summary>
    internal static string ShiftChild(long childId, long parentId)
    {
      return $"Re-attaching child node {NodeLabel(childId)} under its new parent {NodeLabel(parentId)}.\n\n" +
        "After the root split, the two halves of the old node become " +
        "children of the new root, so their parent links are updated here.";
    }

    // ---------------------------------------------------------------
    // Search
    // ---------------------------------------------------------------

    /// <summary>Fires once at the start of a single-key search.</summary>
    internal static string SearchStart(int key, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Looking for key {key}.\n\n" +
          "We start at the root and work down. At each internal node we " +
          "compare the key to pick a child pointer. Even if an internal node " +
          "shows the key we want, we keep going: in a B+Tree that is only a " +
          "routing copy, and the record itself is always in a leaf.";
      }
      return $"Looking for key {key}.\n\n" +
        "We always start at the top (the root) and work our way down. At " +
        "each node we check the keys to decide which path to take. In a " +
        "B-tree the key can be stored at any level, so the search can finish " +
        "as soon as we match it — we do not have to reach a leaf.";
    }

    /// <summary>Fires once at the start of a range search.</summary>
    internal static string SearchRangeStart(string startKey, string endKey, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Looking for all keys between {startKey} and {endKey}.\n\n" +
          "We descend to the leaf holding the first matching key, then follow " +
          "the leaf-level sibling links straight across the bottom of the " +
          "tree. Those links are what make range scans cheap in a B+Tree — " +
          "no need to climb back up through parents.";
      }
      return $"Looking for all keys between {startKey} and {endKey}.\n\n" +
        "We go down to the first matching key, then continue in sorted " +
        "order, collecting every key that fits in the range. A B-tree has no " +
        "leaf-to-leaf links, so this walk has to move back up and down " +
        "through parent nodes as it goes.";
    }

    /// <summary>Fires for each node inspected during a search.</summary>
    internal static string SSearching(long nodeId, bool isBPlus)
    {
      if (isBPlus)
      {
        return $"Checking node {NodeLabel(nodeId)}.\n\n" +
          "We scan this node's keys in order to pick the child pointer to " +
          "follow. If this is a leaf, the key is either here or not in the " +
          "tree at all.";
      }
      return $"Checking node {NodeLabel(nodeId)}.\n\n" +
        "We look at the keys here one by one. If our key is smaller than " +
        "what we see, we go down that path. If we reach the bottom and still " +
        "haven't found it, the key is not in the tree.";
    }

    /// <summary>Fires when a single-key search succeeds.</summary>
    internal static string Found(long nodeId, bool isBPlus)
    {
      string tail = isBPlus
        ? "Search is done. This is a leaf, which in a B+Tree is the only " +
          "place a real record is stored."
        : "Search is done. Because every node keeps its keys in order, we " +
          "only had to check a small number of nodes to get here.";
      return $"Found it! The key is in node {NodeLabel(nodeId)}.\n\n" + tail;
    }

    /// <summary>Fires when a single-key search exhausts the tree.</summary>
    internal static string NotFound(bool isBPlus)
    {
      string tail = isBPlus
        ? "We followed the routing keys down to the leaf where this key " +
          "would have to live, and it is not there. Since every record lives " +
          "in a leaf, it is not anywhere in the tree."
        : "We reached the bottom of the tree with no match. The key simply " +
          "is not in here — there is nowhere else it could be hiding.";
      return "Key not found.\n\n" + tail;
    }

    /// <summary>Fires each time a range scan collects keys from a node.</summary>
    internal static string FoundRange(long nodeId, string collectedKeys, bool isBPlus)
    {
      string tail = isBPlus
        ? "We take every matching key from this leaf, then follow its " +
          "sibling link to the next leaf on the right."
        : "We grab every matching key from this node and keep moving through " +
          "the tree in sorted order until we pass the end of the range.";
      return $"Picked up keys [{collectedKeys}] from node {NodeLabel(nodeId)}.\n\n" + tail;
    }

    /// <summary>Fires once a range scan has collected everything in range.</summary>
    internal static string FoundRangeComplete(string allKeys, bool isBPlus)
    {
      string tail = isBPlus
        ? "We walked across the leaf level collecting everything in the " +
          "range. The results come out already sorted, because the leaves " +
          "themselves are chained in key order."
        : "We traversed the tree in sorted order and collected everything in " +
          "the range. The results are already in order — no extra sorting " +
          "needed.";
      return $"Done! All matching keys: [{allKeys}].\n\n" + tail;
    }
  }
}
