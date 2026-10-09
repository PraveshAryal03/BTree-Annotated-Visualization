using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks.Dataflow;
using System.Xml.Linq;
using System.Windows.Forms;
using BPlusTreeVisualization;
using BTreeVisualization;
using ThreadCommunication;
using BTreeVisualizationNode;
using Microsoft.VisualBasic;
using static System.Windows.Forms.DataFormats;

namespace B_TreeVisualizationGUI
{
  public partial class Form1 : Form
  {
    // Global variables
    int scrollableWidth = 5000;
    int scrollableHeight = 5000;
    private GUITree _tree;
    Dictionary<long, GUINode> nodeDictionary = new Dictionary<long, GUINode>();
    private System.Windows.Forms.Timer scrollTimer;
    private int rootHeight = 0;
    private GUINode? oldRoot;
    private GUINode lastSearched;
    private ConcurrentQueue<(NodeStatus status, long id, int numKeys, int[] keys, Person?[] contents, long altID, int altNumKeys, int[] altKeys, Person?[] altContents)> messageQueue;
    private int animationSpeed;
    private bool animate = true;
    private Task _Producer;
    private long lastHighlightedID;
    private long lastHighlightedAltID;
    private long altShiftHighlightID;
    private CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
    private int _activeKey;

    private void SetStepDescription(string text)
    {
      if (txtDescription != null)
      {
        txtDescription.Text = text;
        txtDescription.SelectionStart = 0;
        txtDescription.ScrollToCaret();
      }
    }

    private static string FormatKeys(int[] keys, int numKeys)
    {
      if (keys == null || numKeys <= 0) return "(empty)";
      int n = Math.Min(numKeys, keys.Length);
      var sb = new System.Text.StringBuilder();
      for (int i = 0; i < n; i++) { if (i > 0) sb.Append(", "); sb.Append(keys[i]); }
      return sb.ToString();
    }

    // Statuses we don't want to delay the animations
    private readonly HashSet<NodeStatus> _delayRequiringStatuses = new HashSet<NodeStatus>
        {
            NodeStatus.Inserted,
            NodeStatus.SplitInsert,
            NodeStatus.Deleted,
            NodeStatus.Forfeit,
            NodeStatus.MergeParent,
            NodeStatus.UnderFlow,
            NodeStatus.Merge,
            NodeStatus.Shift,
            NodeStatus.SSearching,
            NodeStatus.FSearching,
            NodeStatus.Delete,
            NodeStatus.ISearching,
            NodeStatus.DSearching
        };

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public Form1()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    {
      InitializeComponent();
      SetStyle(ControlStyles.DoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
      scrollTimer = new System.Windows.Forms.Timer
      {
        Interval = 200
      };
      scrollTimer.Tick += ScrollTimer_Tick;

#pragma warning disable CS8622 // Nullability of reference types in type of parameter doesn't match the target delegate (possibly because of nullability attributes).
      Resize += new EventHandler(Form1_Resize); // Subscribe to the resize event
#pragma warning restore CS8622 // Nullability of reference types in type of parameter doesn't match the target delegate (possibly because of nullability attributes).
      PositionPanels(); // Initial positioning of the panels
    }

    private async void ScrollTimer_Tick(object? sender, EventArgs e)
    {
      scrollTimer.Stop();

      await Task.Run(() =>
      {
        panel1.Invalidate();
      });
    }

    private async Task Animator()
    {
      btnNext.Enabled = false;
      while (animate)
      {
        await ConsumeOneOutput();
        await Task.Delay(animationSpeed);
      }
      btnNext.Enabled = true;
      return;
    }

    private void StartConsumerTask()
    {
      while (messageQueue.TryDequeue(out var messageToProcess))
      {
        if (nodeDictionary.TryGetValue(lastHighlightedID, out GUINode? node))
        {
          node.nodeHighlighted = false;
          node.lineHighlighted = false;
        }
        if (nodeDictionary.TryGetValue(lastHighlightedAltID, out node))
        {
          node.nodeHighlighted = false;
          node.lineHighlighted = false;
        }

        Invoke((MethodInvoker)delegate
        {
          // Disable the button on the UI thread
          Invoke((MethodInvoker)delegate
                  {
                    // Below are min and max values for the animation speeds and are in milliseconds
                    int minValue = 1000;
                    int maxValue = 10;

                    // Calculate the linear scale factor
                    animationSpeed = minValue + ((maxValue - minValue) * (trbSpeed.Value - 1) / (10 - 1));
                  });
          ProcessFeedback(messageToProcess);
        });

        UpdateGUITreeFromNodes();
      }
      return;
    }

    private void ShowNodesMessageBox()
    {
      StringBuilder message = new StringBuilder();
      message.AppendLine("Node Dictionary Contents:");
      foreach (var nodePair in nodeDictionary)
      {
        var node = nodePair.Value;
        // Keys of the current node
        string keysString = string.Join(", ", node.Keys);
        // IDs of children
        string childrenIds = node.Children != null ? string.Join(", ", node.Children.Select(child => child.ID.ToString())) : "None";

        message.AppendLine($"ID: {nodePair.Key}, Keys: [{keysString}], IsLeaf: {node.IsLeaf}, IsRoot: {node.IsRoot}, Children: [{childrenIds}], Node Height: {node.height}");
        message.AppendLine(); // Add a new line between each printed node for easier reading
      }
      MessageBox.Show(message.ToString(), "Node Dictionary", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ProcessFeedback((NodeStatus status, long id, int numKeys, int[] keys, Person?[] contents, long altID, int altNumKeys, int[] altKeys, Person?[] altContents) feedback)
    {
      // RESET ALL HIGHLIGHTED NODES TO BE NON-HIGHLIGHTED
      if (lastSearched != null)
      {
        lastSearched.Searched = false;
      }
      if (nodeDictionary.Count == 0 && feedback.status == NodeStatus.Inserted)
      {
        Debug.WriteLine($"Node not found. Creating new root. ID={feedback.id}");
        bool isRoot = nodeDictionary.Count == 0;
        GUINode node = new(feedback.id, feedback.keys, true, isRoot, 0, 0);
        nodeDictionary[feedback.id] = node;
        if (chkDebugMode.Checked == true) ShowNodesMessageBox();
        SetHighlightedNode(feedback.id); // Highlights node for animations
        UpdateVisuals(); // Update the panel to show changes
      }
      if (nodeDictionary.TryGetValue(lastHighlightedID, out GUINode? highlightedNode) && highlightedNode != null)
      {
        highlightedNode.nodeHighlighted = false;
        highlightedNode.lineHighlighted = false;
      }
      if (nodeDictionary.TryGetValue(lastHighlightedAltID, out GUINode? highlightedAltNode) && highlightedAltNode != null)
      {
        highlightedAltNode.nodeHighlighted = false;
        highlightedAltNode.lineHighlighted = false;
      }
      Debug.WriteLine($"Received {feedback.status} status.");
      switch (feedback.status)
      {
        case NodeStatus.Insert:
          {
            lblCurrentProcess.Text = $"Starting Insert process for {feedback.keys[0]}";
            _activeKey = (feedback.keys != null && feedback.keys.Length > 0) ? feedback.keys[0] : _activeKey;
            bool isBPlusInsert = chkBTreeTrue.Checked;
            string insertInitDesc = isBPlusInsert
              ? $"Inserting key {_activeKey}.\n\nStarting at the root and heading down to a leaf — that's where all data lives in a B+Tree. Internal nodes just point the way."
              : $"Inserting key {_activeKey}.\n\nStarting at the root and heading down to a leaf. We compare {_activeKey} at each node to pick the right child to follow.";
            SetStepDescription(insertInitDesc);
            break;
          }
        case NodeStatus.ISearching:
          {
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
            {
              lblCurrentProcess.Text = $"Searching {feedback.id} for an adaquate node to add key to.";
              SetHighlightedNode(feedback.id); // Highlights node for animations
              SetHighlightedLine(feedback.id); // Highlights node for animations
              UpdateVisuals(); // Update the panel to show changes
            }
            SetStepDescription($"Inside node {feedback.id}.\n\nChecking whether {_activeKey} belongs here or deeper. If it's a leaf, this is where it goes. If not, we follow the right child pointer down.");
            break;
          }
        case NodeStatus.Inserted:
          {
            lblCurrentProcess.Text = "Inserting key";
            Debug.WriteLine($"Creating or updating GUINode. ID={feedback.id}, Keys={String.Join(", ", feedback.keys)}");
            string kInserted = FormatKeys(feedback.keys, feedback.numKeys);
            string insertedText = $"Key {_activeKey} placed into leaf {feedback.id}.\n\nLeaf now holds: [{kInserted}]. Keys are kept in sorted order.";
            bool createdFirstNode = false;
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              Debug.WriteLine($"Node found. Updating ID={feedback.id}");
              if (node.NumKeys == 0) createdFirstNode = true; // node was freshly created and empty until now
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              node.UpdateNodeWidth();
            }
            else
            {
              createdFirstNode = true;
              lblCurrentProcess.Text += "\nCreated new root node.";
              Debug.WriteLine($"Node not found. Creating new node. ID={feedback.id}");
              bool isRoot = nodeDictionary.Count == 0;
              node = new GUINode(feedback.id, feedback.keys, true, isRoot, 0, 1);
              nodeDictionary[feedback.id] = node;
            }
            if (createdFirstNode)
              insertedText += "\n\nThis is the tree's very first node, so it also becomes the root.";
            SetStepDescription(insertedText);
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.SplitInsert:
          {
            lblCurrentProcess.Text = "Adding key from node being split to new node";
            // Check if node is in the dictionary and is not a duplicate
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && feedback.numKeys != -1)
            {
              // Update node
              node.NumKeys = feedback.numKeys;
              node.Keys = feedback.keys;
              node.UpdateNodeWidth();
            }
            SetStepDescription($"Separator key inserted into parent node {feedback.id}.\n\nParent now holds: [{FormatKeys(feedback.keys, feedback.numKeys)}]. If this fills the parent, it will split too.");
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.NewRoot:
          {
            lblCurrentProcess.Text = "Creating new root as a consequence of the split";
            Debug.WriteLine($"A new root is being assigned. New root node ID={feedback.id}.");
            Debug.WriteLine($"Creating new root GUINode. ID={feedback.id}, Keys={String.Join(", ", feedback.keys)}");
            rootHeight++; // Update global root height
            bool isLeaf = false;
            bool isRoot = true;
            nodeDictionary[feedback.id] = new GUINode(feedback.id, feedback.keys, isLeaf, isRoot, rootHeight, feedback.numKeys);
            if (oldRoot != null)
              oldRoot.IsRoot = false; // Update the old root to not say it's a root anymore
            SetStepDescription($"New root {feedback.id} created with key: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nThe split reached the top — this is the only way the tree grows taller. All leaves are still at the same depth.");
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Split:
          {
            lblCurrentProcess.Text = "Splitting node";
            Debug.WriteLine($"A split has occurred. Split node ID={feedback.id}. Preparing to handle new nodes.");
            if (nodeDictionary[feedback.id].IsRoot == true)
            {
              oldRoot = nodeDictionary[feedback.id]; // Update oldRoot global
            }
            bool isBPlusSplit = chkBTreeTrue.Checked;
            string splitDesc = isBPlusSplit
              ? $"Node {feedback.id} is full and needs to split.\n\nThe node gets cut in half. For a leaf, the boundary key is copied to the parent and stays in the right leaf. For an internal node, the boundary key is pushed up and removed from this level."
              : $"Node {feedback.id} is full and needs to split.\n\nThe middle key gets promoted to the parent, and the node is cut in half. This keeps the tree balanced.";
            SetStepDescription(splitDesc);
            break;
          }
        case NodeStatus.SplitResult:
          {
            Debug.WriteLine($"Creating or updating GUINode from split. ID={feedback.id}, Keys={String.Join(", ", feedback.keys)}");
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
            {
              if (node != null) // Null check
              {
                lblCurrentProcess.Text = "Updating the node that was split";
                // Update node
                node.Keys = feedback.keys;
                node.NumKeys = feedback.numKeys;
                node.UpdateNodeWidth();
                bool isBPlusSplitLeft = chkBTreeTrue.Checked;
                string leftDesc = isBPlusSplitLeft
                  ? $"Node {feedback.id} keeps its lower half: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nThe split point key is also sent up to the parent as a separator — it stays here too."
                  : $"Node {feedback.id} keeps its lower half: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nThe middle key was promoted to the parent. The upper half goes into a new sibling.";
                SetStepDescription(leftDesc);
              }
            }
            else
            {
              lblCurrentProcess.Text = "Creating a new node because of split";
              Debug.WriteLine($"Node not found. Creating new node. ID={feedback.id}");
              bool isLeaf = true;
              bool isRoot = false;
              int height = 0;
              node = new GUINode(feedback.id, feedback.keys, isLeaf, isRoot, height, feedback.numKeys);
              nodeDictionary[feedback.id] = node; // Add node to dictionary
                                                  // Update the parent node's children list to include the new node
              if (feedback.altID != 0 && nodeDictionary.TryGetValue(feedback.altID, out GUINode? altNode))
              {
                altNode.Children.Add(node);
                node.height = Math.Max(0, altNode.height - 1);
                nodeDictionary[lastHighlightedID].nodeHighlighted = false;
                nodeDictionary[lastHighlightedID].lineHighlighted = false;
              }
              bool isBPlusSplitRight = chkBTreeTrue.Checked;
              string rightDesc = isBPlusSplitRight
                ? $"New node {feedback.id} gets the upper half: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nIts first key ({(feedback.numKeys > 0 ? feedback.keys[0].ToString() : "?")}) also becomes the separator in the parent."
                : $"New sibling node {feedback.id} gets the upper half: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nBoth nodes now hold valid amounts of keys.";
              SetStepDescription(rightDesc);
            }
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Delete:
          {
            lblCurrentProcess.Text = "Starting Delete process.";
            SetStepDescription($"Starting deletion.\n\nSearching the tree for the key. Once found it gets removed, and any nodes left with too few keys get fixed on the way back up.");
            break;
          }
        case NodeStatus.DeleteRange:
          {
            lblCurrentProcess.Text = $"Starting Delete process for ";
            if (feedback.keys.Length > 0)
              lblCurrentProcess.Text += $"{feedback.keys[0]}";
            if (feedback.keys.Length == 2)
              if (feedback.keys[0] + 1 != feedback.keys[1])
                lblCurrentProcess.Text += $" to {feedback.keys[1]}";
            lblCurrentProcess.Text += ".";
            bool isSingleDelete = feedback.keys.Length < 2 || feedback.keys[0] + 1 == feedback.keys[1];
            string deleteRangeKey = feedback.keys.Length > 0 ? feedback.keys[0].ToString() : "?";
            string deleteEndKey = feedback.keys.Length > 1 ? (feedback.keys[1] - 1).ToString() : deleteRangeKey;
            string deleteRangeDesc = isSingleDelete
              ? $"Deleting key {deleteRangeKey}.\n\nWalking down to find it, then rebalancing on the way back up."
              : $"Deleting all keys from {deleteRangeKey} to {deleteEndKey}.\n\nSweeping through the leaves to remove everything in range, then rebalancing bottom-up.";
            SetStepDescription(deleteRangeDesc);
            break;
          }
        case NodeStatus.Restoration:
          {
            lblCurrentProcess.Text = $"Starting restoration process for {feedback.id}";
            SetStepDescription($"Fixing the edge of the range delete at node {feedback.id}.\n\nAfter removing a range of keys, nodes on the boundary may be underfull. Walking back up to rebalance them.");
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.DSearching:
          {
            lblCurrentProcess.Text = $"Searching {feedback.id} for keys to delete.";
            SetStepDescription($"Visiting node {feedback.id}.\n\nComparing its keys to the target to decide which way to go next.");
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Deleted:
          {
            if (feedback.numKeys == -1)
            {
              Debug.WriteLine($"Key not found for deletion in node ID={feedback.id}.");
              MessageBox.Show("Key is not in the tree.");
              SetStepDescription($"Key not found in node {feedback.id}.\n\nThe key isn't in the tree — nothing was deleted.");
            }
            else
            {
              // Check if key exists in the dictionary
              if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
              {
                lblCurrentProcess.Text = ("Deleting input key");
                // Update node
                node.Keys = feedback.keys;
                node.NumKeys = feedback.numKeys;
                node.UpdateNodeWidth();
                Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
                SetStepDescription($"Key removed from node {feedback.id}. Left: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nIf this node is now underfull a borrow or merge will follow.");
              }
              else
              {
                Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update after deletion.");
              }
            }
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();//  For debug purposes DELETE LATER
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.DeletedRange:
          {
            if (feedback.numKeys == -1)
            {
              Debug.WriteLine($"Key not found for deletion in node ID={feedback.id}.");
              lblCurrentProcess.Text = $"Nothing was deleted in this node.";
              SetStepDescription($"Node {feedback.id} had no keys in the target range — nothing removed here.");
            }
            else if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              lblCurrentProcess.Text = $"Key(s) were successfully deleted in this node.";
              // Update node
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              node.UpdateNodeWidth();
              Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
              SetStepDescription($"Range keys removed from node {feedback.id}. Left: [{FormatKeys(feedback.keys, feedback.numKeys)}].");
            }
            else
            {
              lblCurrentProcess.Text = $"Something went wrong.";
              Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update after deletion.");
            }
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals();
            break;
          }
        case NodeStatus.FSearching:
          {
            lblCurrentProcess.Text = $"Searching {feedback.id} for right most leaf.";
            SetStepDescription($"Following the rightmost path down from node {feedback.id}.\n\nLooking for the largest key in the left subtree to use as a replacement for the deleted internal key.");
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Forfeit:
          {
            if (feedback.numKeys != -1)
            {
              if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
              {
                lblCurrentProcess.Text = "Retrieving key from node as a consequence of an underflow.";
                // Update node
                node.Keys = feedback.keys;
                node.NumKeys = feedback.numKeys;
                node.UpdateNodeWidth();
                Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
                SetStepDescription($"Node {feedback.id} gives up its largest key as a replacement. Left: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nThis key takes the place of the deleted internal key, keeping the tree sorted.");
              }
              else
              {
                Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update after deletion.");
              }
            }
            else
            {
              lblCurrentProcess.Text = "Couldn't retrieve key because the node was empty.";
              SetStepDescription($"Node {feedback.id} was empty — no key to forfeit.");
            }
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.UpdateKeyValues:
          {
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              node.UpdateNodeWidth();
              Debug.WriteLine($"Node ID={feedback.id} updated after key deletion.");
              SetHighlightedNode(feedback.id);
              UpdateVisuals(); // Update the panel to show changes
              lblCurrentProcess.Text = "Updating the keys of the non-leaf node after key deletion.";
              SetStepDescription($"Internal node {feedback.id} refreshed its separator keys.\n\nIn a B+Tree, these keys are navigation copies — they get updated whenever the leaves below change.");
            }
            break;
          }
        case NodeStatus.Merge:
        case NodeStatus.MergeRoot:
          {
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              lblCurrentProcess.Text = "A merge has occurred. Updating merged node.";
              // Update node
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              if (feedback.status == NodeStatus.MergeRoot)
              {
                node.IsRoot = true;
                rootHeight--;
                SetStepDescription($"Tree shrank: node {feedback.id} is now the root.\n\nThe old root had only one child left, so that child takes over as root. The tree just got one level shorter.");
                if (node.IsLeaf)
                {
                  foreach (var entry in nodeDictionary.ToList())
                  {
                    if (entry.Key != node.ID)
                      nodeDictionary.Remove(entry.Key);
                  }
                }
              }
              else
              {
                bool isBPlusMerge = chkBTreeTrue.Checked;
                string mergeNote = isBPlusMerge
                  ? "The separator in the parent is removed; this may trigger another merge up the tree."
                  : "The parent's separator key descends into the merged node. This may cascade upward.";
                SetStepDescription($"Node {feedback.id} merged with sibling {feedback.altID}.\n\nNeither had keys to spare, so they combined into one. {mergeNote}");
              }
              node.UpdateNodeWidth();
              Debug.WriteLine($"Node ID={feedback.id} updated. Remaining keys: {String.Join(", ", node.Keys)}");
            }
            else
            {
              Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update.");
            }
                        // Eat sibling node
                        if (nodeDictionary.TryGetValue(feedback.altID, out GUINode? sibling) && sibling != null)
                        {
                            lblCurrentProcess.Text += $"\nEating sibling node that had {string.Join(", ", sibling.Keys)} entries";
                            if (feedback.status == NodeStatus.Merge)
                            {
                                if (nodeDictionary[feedback.altID].IsRoot)
                                {
                                    nodeDictionary[feedback.id].IsRoot = true;
                                    rootHeight--;
                                }
                                if (sibling.Children != null)
                                {
                                    if (node != null && node.Children == null)
                                    {
                                        List<GUINode> children = [];
                                        children.AddRange(sibling.Children);
                                        node.Children = children;
                                    }
                                    else
                                    {
                                        nodeDictionary[feedback.id].Children.AddRange(sibling.Children);
                                    }
                                }
                            }
                            // Delete any children references from other nodes
                            foreach (var kvp in nodeDictionary)
                            {
                                GUINode parentNode = kvp.Value;
                                if (parentNode.Children != null)
                                {
                                    for (int i = 0; i < parentNode.Children.Count; i++)
                                    {
                                        if (parentNode.Children[i].ID == feedback.altID)
                                            parentNode.Children.RemoveAt(i);
                                    }
                                    if (parentNode.Children.Count == 0)
                                    {
                                        parentNode.IsLeaf = true;
                                    }
                                }
                            }
                            nodeDictionary.Remove(feedback.altID); // Delete sibling from dicitonary
                            Debug.WriteLine($"Node ID={feedback.altID} deleted.");
                        }
                        else
                        {
                            Debug.WriteLine($"Node with ID={feedback.altID} not found when attempting to update after deletion.");
                        }
                        SetHighlightedNode(feedback.id); // Highlights node for animations
                        SetHighlightedLine(feedback.id); // Highlights node for animations
                        UpdateVisuals();
                        break;
                    }
                case NodeStatus.MergeParent:
                    {
                        lblCurrentProcess.Text = "Updating parent node as a consequence of the merge";
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
                        {
                            node.Keys = feedback.keys; // Update keys array
                            node.NumKeys = feedback.numKeys; // Update NumKeys
                            node.UpdateNodeWidth(); // Recalculate the node's width based on the updated number of keys
                            Debug.WriteLine($"Node ID={feedback.id} updated. Remaining keys: {String.Join(", ", node.Keys)}");
                            SetStepDescription($"Parent node {feedback.id} after child merge: [{FormatKeys(feedback.keys, feedback.numKeys)}].\n\nThe separator between the merged children is gone. If this node is now underfull, another merge may follow.");
                        }
                        else
                        {
                            Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update.");
                        }
                        SetHighlightedNode(feedback.id); // Highlights node for animations
                        SetHighlightedLine(feedback.id); // Highlights node for animations
                        UpdateVisuals(); // Update the panel to show changes
                        break;
                    }
                case NodeStatus.UnderFlow:
                    {
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
                        {
                            // Update keys
                            node.Keys = feedback.keys;
                            node.NumKeys = feedback.numKeys;
                            node.UpdateNodeWidth();
                            Debug.WriteLine($"Node ID={feedback.id} updated. Remaining keys: {String.Join(", ", node.Keys)}");
                        }
                        else
                        {
                            Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update.");
                        }
                        if (nodeDictionary.TryGetValue(feedback.altID, out GUINode? sibling) && sibling != null)
                        {
                            // Bite sibling node
                            sibling.Keys = feedback.altKeys;
                            sibling.NumKeys = feedback.altNumKeys;
                            sibling.UpdateNodeWidth();
                            Debug.WriteLine($"Node ID={feedback.altID} updated. Remaining keys: {String.Join(", ", sibling.Keys)}");
                        }
                        else
                        {
                            Debug.WriteLine($"Node with ID={feedback.altID} not found when attempting to update after deletion.");
                        }
                        lblCurrentProcess.Text = "Node was in underflow and took one or more entries from its sibiling.";
                        SetStepDescription($"Node {feedback.id} was underfull — borrowed from sibling {feedback.altID}.\n\nInstead of merging, a key rotated between the siblings through the parent separator. Cheaper than a full merge.");
                        SetHighlightedNode(feedback.id); // Highlights node for animations
                        SetHighlightedLine(feedback.id); // Highlights node for animations
                        UpdateVisuals(); // Update the panel to show changes
                        break;
                    }
                case NodeStatus.Shift:
                    {
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null &&
                          nodeDictionary.TryGetValue(feedback.altID, out GUINode? childNode) && childNode != null)
                        {
                            // Remove the child from its previous parent
                            foreach (var kvp in nodeDictionary)
                            {
                                GUINode parentNode = kvp.Value;
                                if (parentNode.Children != null && parentNode.Children.Contains(childNode))
                                {
                                    parentNode.Children.Remove(childNode);
                                    if (parentNode.Children.Count == 0)
                                    {
                                        parentNode.IsLeaf = true;
                                    }
                                    break;
                                }
                            }
                            // Add the child to the new parent
                            if (node.Children == null)
                            {
                                node.Children = new List<GUINode>() { childNode };
                            }
                            else
                            {
                                node.Children.Add(childNode);
                                foreach (var child in node.Children)
                                {
                                    child.height = Math.Max(0, node.height - 1);
                                }
                                SetHighlightedNode(feedback.altID, altShiftHighlightID); // Highlights node for animations
                                SetHighlightedLine(feedback.altID, altShiftHighlightID); // Highlights node for animations
                            }
                            lblCurrentProcess.Text = $"Moving {feedback.altID} to new parent.";
                            SetStepDescription($"Child node {feedback.altID} now belongs to parent {feedback.id}.\n\nParent links updated after the split.");
                            node.IsLeaf = false;
                            altShiftHighlightID = feedback.altID;
                            UpdateVisuals(); // Update the panel to show changes
                        }
                        else
                        {
                            lblCurrentProcess.Text = "Something went wrong.";
                        }
                        break;
                    }
                case NodeStatus.Search:
                    {
                        lblCurrentProcess.Text = $"Starting Search process for {feedback.keys[0]}";
                        SetStepDescription($"Searching for key {feedback.keys[0]}.\n\nStarting at the root, heading down. At each node we pick the right path until we find it or hit a dead end.");
                        break;
                    }
                case NodeStatus.SearchRange:
                    {
                        lblCurrentProcess.Text = $"Starting Search process for ";
                        if (feedback.keys.Length > 0)
                            lblCurrentProcess.Text += $"{feedback.keys[0]}";
                        if (feedback.keys.Length == 2)
                            if (feedback.keys[0] + 1 != feedback.keys[1])
                                lblCurrentProcess.Text += $" to {feedback.keys[1]}";
                        lblCurrentProcess.Text += ".";
                        string rangeStart = feedback.keys.Length > 0 ? feedback.keys[0].ToString() : "?";
                        string rangeEnd = feedback.keys.Length == 2 ? feedback.keys[1].ToString() : rangeStart;
                        SetStepDescription($"Searching for all keys from {rangeStart} to {rangeEnd}.\n\nGoing down to the first match, then scanning across the leaves to collect everything in range.");
                        break;
                    }
                case NodeStatus.SSearching:
                    {
                        lblCurrentProcess.Text = $"Searching {feedback.id}.";
                        SetHighlightedNode(feedback.id);
                        SetHighlightedLine(feedback.id);
                        UpdateVisuals();
                        SetStepDescription($"Checking node {feedback.id}.\n\nLooking through its keys to pick the right path down. If we hit the bottom with no match, it's not in the tree.");
                        break;
                    }
                case NodeStatus.Found:
                    {
                        Debug.WriteLine("Received Found status.");
                        if (feedback.numKeys != -1)
                        {
                            lblCurrentProcess.Text = "Key found.";
                            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
                            {
                                node.Searched = true;
                                lastSearched = node;
                                Debug.WriteLine($"Node ID={feedback.id} has been highlighted.");
                            }
                            UpdateVisuals();
                            SetStepDescription($"Found it! Key is in node {feedback.id}.\n\nSearch complete.");
                        }
                        else
                        {
                            lblCurrentProcess.Text = "Key not found.";
                            SetStepDescription($"Key not found.\n\nReached the bottom with no match — it's not in the tree.");
                        }
                        break;
                    }
                case NodeStatus.FoundRange:
                    {
                        lblCurrentProcess.Text = $"Key(s) found: {string.Join(", ", feedback.keys)}";
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
                        {
                            node.Searched = true;
                            lastSearched = node;
                            Debug.WriteLine($"Node ID={feedback.id} has been highlighted.");
                        }
                        SetHighlightedNode(feedback.id);
                        UpdateVisuals();
                        SetStepDescription($"Picked up [{string.Join(", ", feedback.keys.Take(feedback.numKeys))}] from node {feedback.id}.\n\nContinuing right to collect the rest of the range.");
                        break;
                    }
                case NodeStatus.FoundRangeComplete:
                    {
                        lblCurrentProcess.Text = "Listing all entries found.\nThe aggregate of all found range statuses." +
                          $"\n{string.Join(", ", feedback.keys)}";
                        SetStepDescription($"Done! All matching keys: [{string.Join(", ", feedback.keys)}].\n\nScanned the leaves and collected everything in range. Already in order — no sorting needed.");
                        break;
                    }
                case NodeStatus.NodeDeleted:
                    {
                        if (chkDebugMode.Checked == true) ShowNodesMessageBox();
                        lblCurrentProcess.Text = $"Deleting node {feedback.id}";
                        if (nodeDictionary.TryGetValue(feedback.altID, out GUINode? node))
                        {
                            for (int i = 0; i < node.Children.Count; i++)
                            {
                                if (node.Children[i].ID == feedback.id)
                                {
                                    node.Children.RemoveAt(i);
                                }
                            }
                        }
                        // If node is still in the dictionary, delete it
                        if (nodeDictionary.TryGetValue(feedback.id, out node))
                        {
                            Debug.WriteLine($"Node ID={feedback.id} deleted.");
                            nodeDictionary.Remove(feedback.id);
                        }
                        SetStepDescription($"Node {feedback.id} removed from the tree.\n\nIt was emptied by the range delete and is no longer needed.");
                        SetHighlightedNode(feedback.altID); // Highlights node for animations
                        UpdateVisuals(); // Update the panel to show changes
                        break;
                    }
                default:
                    {
                        Debug.WriteLine($"The {feedback.status} status was unknown.");
                        break;
                    }
            }
        }

    private void UpdateVisuals()
    {
      UpdateGUITreeFromNodes();
      panel1.Invalidate();
    }

    private void SetHighlightedNode(long nodeID, long altNodeID = 0)
    {
      lastHighlightedID = nodeID; // Sets node to be highlighted for animations
      lastHighlightedAltID = altNodeID;
      // nodeDictionary[nodeID].nodeHighlighted = true;
      //if (lastHighlightedAltID != 0) nodeDictionary[altNodeID].nodeHighlighted = true;
      // if (lastHighlightedAltID != 0 && nodeDictionary.TryGetValue(altNodeID, out GUINode? altNode))
      //   nodeDictionary[altNode.ID].nodeHighlighted = true;
      if (nodeDictionary.TryGetValue(nodeID, out GUINode? node))
        node.nodeHighlighted = true;
      if (lastHighlightedAltID != 0 && nodeDictionary.TryGetValue(altNodeID, out node))
        node.nodeHighlighted = true;
    }

    private void SetHighlightedLine(long nodeID, long altNodeID = 0)
    {
      lastHighlightedID = nodeID; // Sets node to be highlighted for animations
      lastHighlightedAltID = altNodeID;
      if (nodeDictionary.TryGetValue(nodeID, out GUINode? node))
        node.lineHighlighted = true;
      if (lastHighlightedAltID != 0 && nodeDictionary.TryGetValue(altNodeID, out node))
        node.lineHighlighted = true;
    }

    private void Form1_Resize(object sender, EventArgs e)
    {
      PositionPanels();
    }

    private void PositionPanels()
    {
      // Positioning the buttonsPanel
      // panel2.Height = 100;
      // panel2.Width = this.ClientSize.Width; // Make buttonsPanel width equal to the form's client width
      // panel2.Location = new Point(0, this.ClientSize.Height - panel2.Height); // Align to bottom

      // Positioning the visualsPanel
      // panel1.Location = new Point(0, 0); // Start at top-left corner
      int descriptionWidth = 300;
      int topHeight = this.ClientSize.Height - panel2.Height;
      panel1.Location = new Point(0, 0);
      panel1.Size = new Size(this.ClientSize.Width - descriptionWidth, topHeight); // Fill the space above buttonsPanel, leaving room for the description panel
      panelDescription.Location = new Point(this.ClientSize.Width - descriptionWidth, 0);
      panelDescription.Size = new Size(descriptionWidth, topHeight);

      scrollableWidth = panel1.Width + 5000;
      scrollableHeight = panel1.Height + 5000;

      panel1.AutoScrollMinSize = new Size(scrollableWidth, scrollableHeight);
      //panel1.AutoScrollPosition = new Point((panel1.AutoScrollMinSize.Width - panel1.ClientSize.Width) / 2, 0);

      panel1.Invalidate();
    }

    private void Form1_Load(object sender, EventArgs e)
    {
      InitializeBackend();
      messageQueue = new ConcurrentQueue<(NodeStatus status, long id, int numKeys, int[] keys, Person?[] contents, long altID, int altNumKeys, int[] altKeys, Person?[] altContents)>();
      StartConsumerTask();
      _ = Animator();

      // Create horizontal scroll bar
      System.Windows.Forms.ScrollBar hScrollBar1 = new HScrollBar();
      hScrollBar1.Dock = DockStyle.Bottom;

      hScrollBar1.Scroll += (s, ea) =>
      {
        panel1.HorizontalScroll.Value = hScrollBar1.Value;
        scrollTimer.Start(); // Start the timer when scrolling occurs
      };

      System.Windows.Forms.ScrollBar vScrollBar1 = new VScrollBar();
      vScrollBar1.Dock = DockStyle.Right;

      vScrollBar1.Scroll += (s, ea) =>
      {
        panel1.VerticalScroll.Value = vScrollBar1.Value;
        scrollTimer.Start(); // Start the timer when scrolling occurs
      };

      panel1.AutoScrollMinSize = new Size(scrollableWidth, scrollableHeight);
      panel1.AutoScrollPosition = new Point((panel1.AutoScrollMinSize.Width - panel1.ClientSize.Width) / 2, 0);

      scrollableWidth = panel1.Width + 5000;
      scrollableHeight = panel1.Height + 5000;

      scrollableWidth = panel1.Width + 5000;
      scrollableHeight = panel1.Height + 5000;
    }

    private void panel1_Paint(object sender, PaintEventArgs e)
    {
      if (_tree == null) return; // Check if the tree is initialized

      // Adjustments for drawing
      float adjustedCenterX = scrollableWidth / 2 - panel1.HorizontalScroll.Value;
      float adjustedCenterY = 10 - panel1.VerticalScroll.Value;

      // Calculate tree width
      float width = _tree.CalculateSubtreeWidth(_tree.root);

      // Reset and initialize leafStart before drawing
      _tree.ResetAndInitializeLeafStart();

      // Initialize dictionary
      Dictionary<int, int> heightNodesDrawn = new Dictionary<int, int>();

      // Use the stored tree for drawing
      panel1.SuspendLayout();
      _tree.NodeBounds.Clear(); // Reset the node rectangle map for this frame
      _tree.DrawTree(e.Graphics, _tree.root, adjustedCenterX, adjustedCenterX, adjustedCenterY, width, heightNodesDrawn, _tree.root.height);
      panel1.ResumeLayout(true);
      DrawStepConnector(e.Graphics); // Draw the connector line on top of the tree
    }

    private void DrawStepConnector(Graphics g)
    {
      if (_tree == null || _tree.NodeBounds == null) return;
      float originX = panel1.ClientSize.Width - 2;
      float originY = 30;
      using (var pen = new Pen(Color.DarkOrange, 2f))
      {
        pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
        pen.CustomEndCap = new System.Drawing.Drawing2D.AdjustableArrowCap(5, 5);
        DrawConnectorTo(g, pen, originX, originY, lastHighlightedID);
        if (lastHighlightedAltID != 0)
          DrawConnectorTo(g, pen, originX, originY, lastHighlightedAltID);
      }
    }

    private void DrawConnectorTo(Graphics g, Pen pen, float ox, float oy, long nodeId)
    {
      if (nodeId == 0) return;
      if (_tree.NodeBounds.TryGetValue(nodeId, out System.Drawing.RectangleF r))
        g.DrawLine(pen, ox, oy, r.Right, r.Top + r.Height / 2f);
    }

    private async void btnInsert_Click(object sender, EventArgs e)
    {
      if (string.IsNullOrWhiteSpace(txtInputData.Text))
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (int.TryParse(txtInputData.Text, out int keyToInsert))
      {
        Debug.WriteLine($"Attempting to insert key: {keyToInsert}");
        await inputBuffer.SendAsync((TreeCommand.Insert, keyToInsert, 0, new Person(keyToInsert.ToString())));
      }
      else
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }

      // Clear input textbox
      txtInputData.ForeColor = Color.Black;
      txtInputData.Text = "Insert Data Here...";
    }

    private async void btnInfo_Click(object sender, EventArgs e)
    {
      Form formPopup = new()
      {
        Width = 1500,
        Height = 1200
      };
      WebBrowser WebBrowser1 = new();
      Uri uri = new(Path.GetFullPath(@"\\index.html"));
      WebBrowser1.AllowNavigation = true;
      WebBrowser1.DocumentCompleted += new WebBrowserDocumentCompletedEventHandler(wb_DocumentCompleted);
      WebBrowser1.Navigate(uri);
      WebBrowser1.Width = 1450;
      WebBrowser1.Height = 1140;
      WebBrowser1.Dock = DockStyle.Fill;
      formPopup.Controls.Add(WebBrowser1);
      formPopup.ShowDialog();
    }

    private void wb_DocumentCompleted(object sender, WebBrowserDocumentCompletedEventArgs e)
    {
      WebBrowser wb = sender as WebBrowser;
      // wb.Document is not null at this point
    }

    private async void btnInsertMany_Click(object sender, EventArgs e)
    {
      cancellationTokenSource = new CancellationTokenSource(); // Reset the token source for a new operation
      if (string.IsNullOrWhiteSpace(txtInputData.Text))
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (int.TryParse(txtInputData.Text, out int keyToInsert))
      {
        Debug.WriteLine($"Attempting to insert key: {keyToInsert}");

        for (int i = 0; i < keyToInsert; i++)
        {
          if (cancellationTokenSource.IsCancellationRequested)
          {
            Debug.WriteLine("Operation cancelled due to duplicate key found.");
            //await inputBuffer.SendAsync((TreeCommand.Insert, i, new Person(keyToInsert.ToString())));
            //int delay = Invoke(new Func<int>(() => animationSpeed));
            break; // Exit the loop if cancellation is requested
          }
          Random random = new();
          await inputBuffer.SendAsync((TreeCommand.Insert, random.Next(1000), 0, new Person(keyToInsert.ToString())));
          int delay = Invoke(new Func<int>(() => animationSpeed));
          await Task.Delay(delay);
        }
      }
      else
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }

      // Clear input textbox
      txtInputData.ForeColor = Color.Black;
      txtInputData.Text = "Insert Data Here...";
    }

    private async void btnDelete_Click(object sender, EventArgs e)
    {
      if (string.IsNullOrWhiteSpace(txtInputData.Text))
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (int.TryParse(txtInputData.Text, out int keyToDelete))
      {
        Debug.WriteLine($"Attempting to delete key: {keyToDelete}");
        await inputBuffer.SendAsync((TreeCommand.Delete, keyToDelete, 0, null));
      }
      else
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }

      // Clear input textbox
      txtInputData.ForeColor = Color.Black;
      txtInputData.Text = "Insert Data Here...";
    }

    private async void btnSearch_Click(object sender, EventArgs e)
    {
      if (string.IsNullOrWhiteSpace(txtInputData.Text))
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (int.TryParse(txtInputData.Text, out int keyToSearch))
      {
        Debug.WriteLine($"Attempting to search for key: {keyToSearch}");
        await inputBuffer.SendAsync((TreeCommand.Search, keyToSearch, 0, null));
      }
      else
      {
        MessageBox.Show("Please enter a valid integer key.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }

      // Clear input textbox
      txtInputData.ForeColor = Color.Black;
      txtInputData.Text = "Insert Data Here...";
    }

    private void btnclear_Click(object sender, EventArgs e)
    {
      ResetTreeAndForm();
    }

    private void btnPlayAndPause_Click(object sender, EventArgs e)
    {
      if (animate)
      {
        animate = false;
      }
      else
      {
        animate = true;
        _ = Animator();
      }
    }

    private void btnSearchDeleteRange_Click(object sender, EventArgs e)
    {
      DisableButtonEvents();
      PopupForm frm = new PopupForm(this);
      frm.Show();
    }

    public void SearchOrDeleteOverRange(string start, string end, string command)
    {
      // Check if either txtStart or txtEnd is empty or whitespace
      if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
      {
        MessageBox.Show("Please enter valid integer keys for both start and end.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (int.TryParse(start, out int startKey) && int.TryParse(end, out int endKey))
      {
        Debug.WriteLine($"Attempting to search or delete for keys in the range: {startKey} to {endKey}");
        if (command == "search")
        {
          inputBuffer.SendAsync((TreeCommand.SearchRange, startKey, endKey, null));
        }
        else if (command == "delete")
        {
          inputBuffer.SendAsync((TreeCommand.DeleteRange, startKey, endKey, null));
        }
      }
      else
      {
        MessageBox.Show("Please enter valid integer keys for both start and end.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }
    }

    private async void btnNext_Click(object sender, EventArgs e)
    {
      await ConsumeOneOutput();
    }

    private async Task ConsumeOneOutput()
    {
      if (outputBuffer.Count > 0)
      {
        _ = Task.Run(async () =>
        {
          Invoke((MethodInvoker)delegate
          {
            DisableButtonEvents();
          });
          while (outputBuffer.Count > 0)
          {
            await Task.Delay(1000);
          }
          Invoke((MethodInvoker)delegate
          {
            EnableButtonEvents();
          });
        });
        if (!animate)
          btnNext.Enabled = false;
        (NodeStatus status, long id, int numKeys, int[] keys, Person?[] contents, long altID, int altNumKeys, int[] altKeys, Person?[] altContents) recieved = await outputBuffer.ReceiveAsync();
        // Create a deep copy of the keys and altKeys arrays to ensure they are not modified elsewhere
        (NodeStatus status, long id, int numKeys, int[] keys, Person?[] contents, long altID, int altNumKeys, int[] altKeys, Person?[] altContents) feedbackCopy;
        feedbackCopy.status = recieved.status;
        feedbackCopy.id = recieved.id;
        feedbackCopy.numKeys = recieved.numKeys;
        feedbackCopy.altID = recieved.altID;
        feedbackCopy.altNumKeys = recieved.altNumKeys;
        feedbackCopy.keys = new int[recieved.keys.Length];
        feedbackCopy.contents = new Person[recieved.keys.Length];
        feedbackCopy.altKeys = new int[recieved.altKeys.Length];
        feedbackCopy.altContents = new Person[recieved.altKeys.Length];
        for (int i = 0; i < recieved.numKeys; i++)
        {
          feedbackCopy.keys[i] = recieved.keys[i];
          if (i < recieved.contents.Length)
            feedbackCopy.contents[i] = recieved.contents[i];
        }
        for (int i = 0; i < recieved.altNumKeys; i++)
        {
          feedbackCopy.altKeys[i] = recieved.altKeys[i];
          if (i < recieved.altContents.Length)
            feedbackCopy.altContents[i] = recieved.altContents[i];
        }

        messageQueue.Enqueue(feedbackCopy);
        StartConsumerTask();
        if (!animate)
          btnNext.Enabled = true;
      }
    }

    private void txt_txtInputData_Enter(object sender, EventArgs e)
    {
      if (txtInputData.Text == "Insert Data Here...")
      {
        txtInputData.ForeColor = Color.Black;
        txtInputData.Text = "";
      }
    }

    private void txt_txtInputData_Leave(object sender, EventArgs e)
    {
      if (txtInputData.Text.Length == 0)
      {
        txtInputData.ForeColor = Color.Black;
        txtInputData.Text = "Insert Data Here...";
      }
    }

    private void cmbxMaxDegree_SelectedIndexChanged(object sender, EventArgs e)
    {
      ResetTreeAndForm();
    }

    private async void ResetTreeAndForm()
    {
      messageQueue = new ConcurrentQueue<(NodeStatus, long, int, int[], Person?[], long, int, int[], Person?[])>();
      await Task.Run(() =>
      {
        Thread.Sleep(100);
      });

      EnableButtonEvents();

      // THIS BELOW COULD BE NULLABLE STILL
      _tree = null!;
      int degree = 3; // Default value
      bool parseSuccess = false;
      if (cmbxMaxDegree.SelectedItem != null)
      {
        parseSuccess = Int32.TryParse(cmbxMaxDegree.SelectedItem.ToString(), out degree);
      }
      degree = parseSuccess ? degree : 3;
      nodeDictionary = new Dictionary<long, GUINode>();
      await inputBuffer.SendAsync((TreeCommand.Tree, degree, 0, default(Person?)));
      panel1.Invalidate();
      rootHeight = 0;
      oldRoot = default;

      // Clear input textbox
      txtInputData.ForeColor = Color.Black;
      txtInputData.Text = "Insert Data Here...";
      lblCurrentProcess.Text = "";
    }

    private void chkBTreeTrue_CheckedChanged(object sender, EventArgs e)
    {
      btnSearchDeleteRange.Enabled = !chkBTreeTrue.Checked;
      ResetTreeAndForm();
      InitializeBackend();
    }

    private void DisableButtonEvents()
    {
      btnSearch.Enabled = false;
      btnDelete.Enabled = false;
      btnInsert.Enabled = false;
      btnInsertMany.Enabled = false;
      btnclear.Enabled = false;
      cmbxMaxDegree.Enabled = false;
      btnSearchDeleteRange.Enabled = false;
    }

    public void EnableButtonEvents()
    {
      btnSearch.Enabled = true;
      btnDelete.Enabled = true;
      btnInsert.Enabled = true;
      btnInsertMany.Enabled = true;
      btnclear.Enabled = true;
      cmbxMaxDegree.Enabled = true;
      if (!chkBTreeTrue.Checked)
        btnSearchDeleteRange.Enabled = true;
    }

    private void UpdateGUITreeFromNodes()
    {
      GUINode? rootNode = DetermineRootNode();
      if (rootNode != null)
      {
        _tree = new GUITree(rootNode, panel1);
        //_tree.ResetAndInitializeLeafStart();
        panel1.Invalidate();
      }
    }

    private GUINode? DetermineRootNode()
    {
      foreach (var node in nodeDictionary)
      {
        if (node.Value.IsRoot)
        {
          return node.Value;
        }
      }
      return null;
    }

    // Define the Person class
    public class Person
    {
      public string Name { get; set; }

      public Person(string name)
      {
        Name = name;
      }
    }

    BufferBlock<(
      NodeStatus status,
      long id,
      int numKeys,
      int[] keys,
      Person?[] contents,
      long altID,
      int altNumKeys,
      int[] altKeys,
      Person?[] altContents
      )> outputBuffer = new();

    private BufferBlock<(
      TreeCommand action,
      int key,
      int endKey,
      Person? content
      )> inputBuffer = new();

    private void InitializeBackend()
    {
      if (_Producer != null)
      {
        inputBuffer.Complete();
        outputBuffer.Complete();
        _Producer.Wait();
        inputBuffer = new();
        outputBuffer = new();
        _Producer.Dispose();
      }
      if (!chkBTreeTrue.Checked)
      {
        _Producer = Task.Run(async () =>
        {
          BTree<Person> _Tree = new BTree<Person>(3, outputBuffer);
          try
          {
            while (await inputBuffer.OutputAvailableAsync())
            {
              (TreeCommand action, int key, int endKey, Person? content) = inputBuffer.Receive();
              switch (action)
              {
                case TreeCommand.Insert:
                  _Tree.Insert(key, content ?? throw new NullContentReferenceException("Insert on tree with null content."));
                  break;
                case TreeCommand.Delete:
                  _Tree.Delete(key);
                  break;
                case TreeCommand.DeleteRange:
                  _Tree.DeleteRange(key, endKey);
                  break;
                case TreeCommand.Search:
                  _Tree.Search(key);
                  break;
                case TreeCommand.SearchRange:
                  _Tree.Search(key, endKey);
                  break;
                case TreeCommand.Close:
                  break;
                case TreeCommand.Tree:
                  _Tree = new BTree<Person>(key, outputBuffer); // This may not be correct, but it works for now
                  Debug.WriteLine("Handling Tree command");
                  break;
                default:
                  Debug.WriteLine("TreeCommand:{0} not recognized", action);
                  break;
              }
            }
          }
          catch (Exception ex)
          {
            Debug.WriteLine($"Error in Producer task: {ex.Message}");
          }
          finally
          {
            // Complete the buffer when done processing commands
            outputBuffer.Complete();
          }
        });
      }
      else if (chkBTreeTrue.Checked)
      {
        _Producer = Task.Run(async () =>
        {
          BPlusTree<Person> _Tree = new(3, outputBuffer);
          try
          {
            while (await inputBuffer.OutputAvailableAsync())
            {
              (TreeCommand action, int key, int endKey, Person? content) = inputBuffer.Receive();
              switch (action)
              {
                case TreeCommand.Insert:
                  _Tree.Insert(key, content ?? throw new NullContentReferenceException("Insert on tree with null content."));
                  break;
                case TreeCommand.Delete:
                  _Tree.Delete(key);
                  break;
                case TreeCommand.Search:
                  _Tree.Search(key);
                  break;
                case TreeCommand.Close:
                  inputBuffer.Complete();
                  break;
                case TreeCommand.Tree:
                  _Tree = new BPlusTree<Person>(key, outputBuffer); // This may not be correct, but it works for now
                  Debug.WriteLine("Handling Tree command");
                  break;
                default:
                  Debug.WriteLine("TreeCommand:{0} not recognized", action);
                  break;
              }
            }
          }
          catch (Exception ex)
          {
            Debug.WriteLine($"Error in Producer task: {ex.Message}");
          }
          finally
          {
            // Complete the buffer when done processing commands
            outputBuffer.Complete();
          }
        });
      }
    }
  }
}