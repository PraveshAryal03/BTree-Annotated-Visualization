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

    private enum TreeType { BTree, BPlusTree, BStarTree }

    private TreeType SelectedTreeType =>
      cmbTreeType.SelectedIndex switch
      {
        1 => TreeType.BPlusTree,
        2 => TreeType.BStarTree,
        _ => TreeType.BTree
      };

    private bool IsBPlusMode => SelectedTreeType == TreeType.BPlusTree;

    // Gates SetStepDescription so the engine's initial empty-root "Inserted"
    // message never reaches the annotation panel.
    private bool _userOperationStarted;
    private static readonly HashSet<NodeStatus> _operationStartStatuses = new()
    {
      NodeStatus.Insert, NodeStatus.Delete, NodeStatus.DeleteRange,
      NodeStatus.Search, NodeStatus.SearchRange
    };

    // Step counter — read by UpdateDescriptionHeader. _history records one
    // snapshot per counted step, so "Step N" and Previous/Restart always agree.
    private int _currentStep = 0;
    private int _stepCount = 0;
    private bool _operationDone = false;
    private string _operationLabel = "";
    private readonly StepHistory _history = new StepHistory();

    private void BeginOperation(string label)
    {
      _operationLabel = label;
      _currentStep = 1;
      _stepCount = 0;
      _operationDone = false;
      _history.Clear();
      UpdateDescriptionHeader();
    }

    private void AdvanceStep()
    {
      _currentStep++;
      UpdateDescriptionHeader();
    }

    // Call after the output buffer drains — total is now known.
    internal void FinishOperation()
    {
      _operationDone = true;
      _stepCount = _currentStep;
      UpdateDescriptionHeader();
    }

    private void UpdateDescriptionHeader()
    {
      if (lblDescriptionHeader == null || _operationLabel == "") return;
      int shownStep = _history.IsBrowsing ? _history.Current.StepNumber : _currentStep;
      string stepPart = _operationDone
        ? $"Step {shownStep} of {_stepCount}"
        : $"Step {shownStep}";
      lblDescriptionHeader.Text = $"{stepPart} · {_operationLabel}";
    }

    private void SetStepDescription(string text)
    {
      if (txtDescription != null && _userOperationStarted)
      {
        // WinForms TextBox only breaks lines on "\r\n", not bare "\n".
        txtDescription.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        txtDescription.SelectionStart = 0;
        txtDescription.ScrollToCaret();
      }
    }

    internal static string FormatKeys(int[] keys, int numKeys)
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
          int stepBefore = _currentStep;
          int recordedBefore = _history.Count;
          ProcessFeedback(messageToProcess);
          // A new step, or the first message after BeginOperation cleared the history.
          bool isNewStep = _currentStep != stepBefore || _history.Count < recordedBefore;
          RecordHistoryStep(isNewStep);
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
        highlightedNode.leafLinkHighlighted = false;
      }
      if (nodeDictionary.TryGetValue(lastHighlightedAltID, out GUINode? highlightedAltNode) && highlightedAltNode != null)
      {
        highlightedAltNode.nodeHighlighted = false;
        highlightedAltNode.lineHighlighted = false;
        highlightedAltNode.leafLinkHighlighted = false;
      }
      Debug.WriteLine($"Received {feedback.status} status.");
      if (_operationStartStatuses.Contains(feedback.status))
        _userOperationStarted = true;
      switch (feedback.status)
      {
        case NodeStatus.Insert:
          {
            lblCurrentProcess.Text = $"Starting Insert process for {feedback.keys[0]}";
            _activeKey = (feedback.keys != null && feedback.keys.Length > 0) ? feedback.keys[0] : _activeKey;
            BeginOperation($"inserting {_activeKey}");
            SetStepDescription(StepDescriptions.InsertStart(_activeKey, IsBPlusMode));
            break;
          }
        case NodeStatus.ISearching:
          {
            AdvanceStep();
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
            {
              lblCurrentProcess.Text = $"Searching {feedback.id} for an adaquate node to add key to.";
              SetHighlightedNode(feedback.id); // Highlights node for animations
              SetHighlightedLine(feedback.id); // Highlights node for animations
              UpdateVisuals(); // Update the panel to show changes
            }
            SetStepDescription(StepDescriptions.ISearching(feedback.id, _activeKey, IsBPlusMode));
            break;
          }
        case NodeStatus.Inserted:
          {
            AdvanceStep();
            lblCurrentProcess.Text = "Inserting key";
            Debug.WriteLine($"Creating or updating GUINode. ID={feedback.id}, Keys={String.Join(", ", feedback.keys)}");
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
            SetStepDescription(StepDescriptions.Inserted(feedback.id, _activeKey, feedback.keys, feedback.numKeys, createdFirstNode, IsBPlusMode));
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.SplitInsert:
          {
            AdvanceStep();
            lblCurrentProcess.Text = "Adding key from node being split to new node";
            // Check if node is in the dictionary and is not a duplicate
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && feedback.numKeys != -1)
            {
              // Update node
              node.NumKeys = feedback.numKeys;
              node.Keys = feedback.keys;
              node.UpdateNodeWidth();
            }
            SetStepDescription(StepDescriptions.SplitInsert(feedback.id, feedback.keys, feedback.numKeys, IsBPlusMode));
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.NewRoot:
          {
            AdvanceStep();
            lblCurrentProcess.Text = "Creating new root as a consequence of the split";
            Debug.WriteLine($"A new root is being assigned. New root node ID={feedback.id}.");
            Debug.WriteLine($"Creating new root GUINode. ID={feedback.id}, Keys={String.Join(", ", feedback.keys)}");
            rootHeight++; // Update global root height
            bool isLeaf = false;
            bool isRoot = true;
            nodeDictionary[feedback.id] = new GUINode(feedback.id, feedback.keys, isLeaf, isRoot, rootHeight, feedback.numKeys);
            if (oldRoot != null)
              oldRoot.IsRoot = false; // Update the old root to not say it's a root anymore
            SetStepDescription(StepDescriptions.NewRoot(feedback.id, feedback.keys, feedback.numKeys, IsBPlusMode));
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Split:
          {
            AdvanceStep();
            lblCurrentProcess.Text = "Splitting node";
            Debug.WriteLine($"A split has occurred. Split node ID={feedback.id}. Preparing to handle new nodes.");
            if (nodeDictionary[feedback.id].IsRoot == true)
            {
              oldRoot = nodeDictionary[feedback.id]; // Update oldRoot global
            }
            bool splitNodeIsLeaf = nodeDictionary.TryGetValue(feedback.id, out GUINode? splitNode) && splitNode.IsLeaf;
            SetStepDescription(StepDescriptions.Split(feedback.id, splitNodeIsLeaf, IsBPlusMode));
            break;
          }
        case NodeStatus.SplitResult:
          {
            AdvanceStep();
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
                SetStepDescription(StepDescriptions.SplitResultLower(feedback.id, feedback.keys, feedback.numKeys, node.IsLeaf, IsBPlusMode));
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
              SetStepDescription(StepDescriptions.SplitResultSibling(feedback.id, feedback.keys, feedback.numKeys, isLeaf, IsBPlusMode));
            }
            if (chkDebugMode.Checked == true) ShowNodesMessageBox();
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Delete:
          {
            // B+Tree-only: B-Tree's Delete(key) always forwards to DeleteRange(key, key + 1)
            // instead, so this status is never emitted by the B-Tree engine.
            _activeKey = feedback.keys.Length > 0 ? feedback.keys[0] : _activeKey;
            lblCurrentProcess.Text = $"Starting Delete process for {_activeKey}.";
            BeginOperation($"deleting {_activeKey}");
            SetStepDescription(StepDescriptions.Delete(_activeKey));
            break;
          }
        case NodeStatus.DeleteRange:
          {
            bool isSingleKey = feedback.keys.Length < 2 || feedback.keys[0] + 1 == feedback.keys[1];
            _activeKey = feedback.keys.Length > 0 ? feedback.keys[0] : _activeKey;
            lblCurrentProcess.Text = $"Starting Delete process for ";
            if (feedback.keys.Length > 0)
              lblCurrentProcess.Text += $"{feedback.keys[0]}";
            if (feedback.keys.Length == 2)
              if (!isSingleKey)
                lblCurrentProcess.Text += $" to {feedback.keys[1]}";
            lblCurrentProcess.Text += ".";
            int rangeEndKey = feedback.keys.Length == 2 ? feedback.keys[1] : _activeKey;
            string rangeLabel = isSingleKey
              ? $"deleting {_activeKey}"
              : $"deleting {_activeKey}–{rangeEndKey - 1}";
            BeginOperation(rangeLabel);
            SetStepDescription(StepDescriptions.DeleteRangeStart(_activeKey, rangeEndKey, isSingleKey));
            break;
          }
        case NodeStatus.Restoration:
          {
            AdvanceStep();
            lblCurrentProcess.Text = $"Starting restoration process for {feedback.id}";
            SetStepDescription(StepDescriptions.Restoration(feedback.id));
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.DSearching:
          {
            AdvanceStep();
            lblCurrentProcess.Text = $"Searching {feedback.id} for keys to delete.";
            SetStepDescription(StepDescriptions.DSearching(feedback.id, _activeKey, IsBPlusMode));
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Deleted:
          {
            AdvanceStep();
            if (feedback.numKeys == -1)
            {
              Debug.WriteLine($"Key not found for deletion in node ID={feedback.id}.");
              lblCurrentProcess.Text = "Key is not in the tree.";
              SetStepDescription(StepDescriptions.DeletedNotFound(IsBPlusMode));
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
                SetStepDescription(StepDescriptions.Deleted(feedback.id, feedback.keys, feedback.numKeys, IsBPlusMode));
                Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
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
            AdvanceStep();
            if (feedback.numKeys == -1)
            {
              Debug.WriteLine($"Key not found for deletion in node ID={feedback.id}.");
              lblCurrentProcess.Text = $"Nothing was deleted in this node.";
              SetStepDescription(StepDescriptions.DeletedRangeNothing());
            }
            else if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              lblCurrentProcess.Text = $"Key(s) were successfully deleted in this node.";
              // Update node
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              node.UpdateNodeWidth();
              SetStepDescription(StepDescriptions.DeletedRangeSuccess(feedback.id, feedback.keys, feedback.numKeys));
              Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
            }
            else
            {
              lblCurrentProcess.Text = $"Something went wrong: node {feedback.id} was not found.";
              Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update after deletion.");
            }
            SetHighlightedNode(feedback.id); // Highlights node for animations
            UpdateVisuals();
            break;
          }
        case NodeStatus.FSearching:
          {
            AdvanceStep();
            lblCurrentProcess.Text = $"Searching {feedback.id} for right most leaf.";
            SetStepDescription(StepDescriptions.FSearching(feedback.id));
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.Forfeit:
          {
            AdvanceStep();
            if (feedback.numKeys != -1)
            {
              if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
              {
                lblCurrentProcess.Text = "Retrieving key from node as a consequence of an underflow.";
                // Update node
                node.Keys = feedback.keys;
                node.NumKeys = feedback.numKeys;
                node.UpdateNodeWidth();
                SetStepDescription(StepDescriptions.Forfeit(feedback.id, feedback.keys, feedback.numKeys, true));
                Debug.WriteLine($"Node ID={feedback.id} updated after key deletion. Remaining keys: {String.Join(", ", node.Keys)}");
              }
              else
              {
                Debug.WriteLine($"Node with ID={feedback.id} not found when attempting to update after deletion.");
              }
            }
            else
            {
              lblCurrentProcess.Text = "Couldn't retrieve key because the node was empty.";
              SetStepDescription(StepDescriptions.Forfeit(feedback.id, feedback.keys, feedback.numKeys, false));
            }
            SetHighlightedNode(feedback.id); // Highlights node for animations
            SetHighlightedLine(feedback.id); // Highlights node for animations
            UpdateVisuals(); // Update the panel to show changes
            break;
          }
        case NodeStatus.UpdateKeyValues:
          {
            AdvanceStep();
            if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
            {
              node.Keys = feedback.keys;
              node.NumKeys = feedback.numKeys;
              node.UpdateNodeWidth();
              Debug.WriteLine($"Node ID={feedback.id} updated after key deletion.");
              SetHighlightedNode(feedback.id);
              UpdateVisuals(); // Update the panel to show changes
              lblCurrentProcess.Text = "Updating the keys of the non-leaf node after key deletion.";
              SetStepDescription(StepDescriptions.UpdateKeyValues(feedback.id, feedback.keys, feedback.numKeys));
            }
            break;
          }
        case NodeStatus.Merge:
        case NodeStatus.MergeRoot:
          {
            AdvanceStep();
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
                if (node.IsLeaf)
                {
                  foreach (var entry in nodeDictionary.ToList())
                  {
                    if (entry.Key != node.ID)
                      nodeDictionary.Remove(entry.Key);
                  }
                }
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
                        // sibling is still a valid reference here (TryGetValue always assigns its
                        // out parameter); its IsRoot flag reflects state from before the merge,
                        // since only the merged node's IsRoot is ever written above.
                        if (feedback.status == NodeStatus.MergeRoot)
                        {
                          SetStepDescription(StepDescriptions.MergeRoot(feedback.id, feedback.keys, feedback.numKeys, IsBPlusMode));
                        }
                        else if (sibling != null && sibling.IsRoot)
                        {
                          SetStepDescription(StepDescriptions.MergeCollapsesRoot(feedback.id, feedback.altID));
                        }
                        else
                        {
                          int[] siblingKeysForText = sibling?.Keys ?? System.Array.Empty<int>();
                          SetStepDescription(StepDescriptions.Merge(feedback.id, feedback.altID, siblingKeysForText, IsBPlusMode));
                        }
                        SetHighlightedNode(feedback.id); // Highlights node for animations
                        SetHighlightedLine(feedback.id); // Highlights node for animations
                        UpdateVisuals();
                        break;
                    }
                case NodeStatus.MergeParent:
                    {
                        AdvanceStep();
                        lblCurrentProcess.Text = "Updating parent node as a consequence of the merge";
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node) && node != null)
                        {
                            node.Keys = feedback.keys; // Update keys array
                            node.NumKeys = feedback.numKeys; // Update NumKeys
                            node.UpdateNodeWidth(); // Recalculate the node's width based on the updated number of keys
                            SetStepDescription(StepDescriptions.MergeParent(feedback.id, feedback.keys, feedback.numKeys));
                            Debug.WriteLine($"Node ID={feedback.id} updated. Remaining keys: {String.Join(", ", node.Keys)}");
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
                        AdvanceStep();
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
                        SetStepDescription(StepDescriptions.UnderFlow(feedback.id, feedback.keys, feedback.numKeys, feedback.altID, feedback.altKeys, feedback.altNumKeys, IsBPlusMode));
                        SetHighlightedNode(feedback.id); // Highlights node for animations
                        SetHighlightedLine(feedback.id); // Highlights node for animations
                        UpdateVisuals(); // Update the panel to show changes
                        break;
                    }
                case NodeStatus.Shift:
                    {
                        AdvanceStep();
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
                            SetStepDescription(StepDescriptions.ShiftChild(feedback.altID, feedback.id));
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
                        BeginOperation($"searching {feedback.keys[0]}");
                        SetStepDescription(StepDescriptions.SearchStart(feedback.keys[0], IsBPlusMode));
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
                        BeginOperation($"searching {rangeStart}–{rangeEnd}");
                        SetStepDescription(StepDescriptions.SearchRangeStart(rangeStart, rangeEnd, IsBPlusMode));
                        break;
                    }
                case NodeStatus.SSearching:
                    {
                        AdvanceStep();
                        lblCurrentProcess.Text = $"Searching {feedback.id}.";
                        SetHighlightedNode(feedback.id);
                        SetHighlightedLine(feedback.id);
                        UpdateVisuals();
                        SetStepDescription(StepDescriptions.SSearching(feedback.id, IsBPlusMode));
                        break;
                    }
                case NodeStatus.Found:
                    {
                        AdvanceStep();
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
                            SetStepDescription(StepDescriptions.Found(feedback.id, IsBPlusMode));
                        }
                        else
                        {
                            lblCurrentProcess.Text = "Key not found.";
                            SetStepDescription(StepDescriptions.NotFound(IsBPlusMode));
                        }
                        break;
                    }
                case NodeStatus.FoundRange:
                    {
                        AdvanceStep();
                        lblCurrentProcess.Text = $"Key(s) found: {string.Join(", ", feedback.keys)}";
                        if (nodeDictionary.TryGetValue(feedback.id, out GUINode? node))
                        {
                            node.Searched = true;
                            node.leafLinkHighlighted = true; // highlight the sibling arrow leaving this leaf
                            lastSearched = node;
                            Debug.WriteLine($"Node ID={feedback.id} has been highlighted.");
                        }
                        SetHighlightedNode(feedback.id);
                        UpdateVisuals();
                        SetStepDescription(StepDescriptions.FoundRange(feedback.id, string.Join(", ", feedback.keys.Take(feedback.numKeys)), IsBPlusMode));
                        break;
                    }
                case NodeStatus.FoundRangeComplete:
                    {
                        AdvanceStep();
                        lblCurrentProcess.Text = "Listing all entries found.\nThe aggregate of all found range statuses." +
                          $"\n{string.Join(", ", feedback.keys)}";
                        SetStepDescription(StepDescriptions.FoundRangeComplete(string.Join(", ", feedback.keys), IsBPlusMode));
                        break;
                    }
                case NodeStatus.NodeDeleted:
                    {
                        AdvanceStep();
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
                        SetStepDescription(StepDescriptions.NodeDeleted(feedback.id, feedback.altID, IsBPlusMode));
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
      // Width comes from the designer rather than being repeated here, so the
      // connector origin in DrawStepConnector always matches the real layout.
      int descriptionWidth = panelDescription.Width;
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
      _tree.DrawLeafLinks(e.Graphics, IsBPlusMode); // B+Tree sibling arrows
      panel1.ResumeLayout(true);
      DrawStepConnector(e.Graphics); // Draw the connector line on top of the tree
    }

    // Vertical gap between connector lines when a step involves two nodes, so
    // the two lines leave the description panel separately instead of overlapping.
    private const float ConnectorFanSpacing = 18f;

    /// <summary>
    /// Draws the line asked for in step 1 of the project brief: a connector from
    /// the description panel to the node(s) the current step is explaining.
    /// A split highlights two nodes at once (the node keeping the lower keys and
    /// the new sibling), so this can draw more than one line.
    /// </summary>
    private void DrawStepConnector(Graphics g)
    {
      if (_tree == null || _tree.NodeBounds == null || _tree.NodeBounds.Count == 0) return;

      // Nodes this step is about. altID carries the second node of a split, or
      // the child being re-attached during a root split.
      List<long> targets = new List<long>();
      if (lastHighlightedID != 0) targets.Add(lastHighlightedID);
      if (lastHighlightedAltID != 0 && lastHighlightedAltID != lastHighlightedID)
        targets.Add(lastHighlightedAltID);
      if (targets.Count == 0) return;

      // The description panel is flush against panel1's right edge, so the line
      // starts on that boundary and appears to come out of the explanation text.
      float originX = panel1.ClientSize.Width - 1;
      float baseY = DescriptionAnchorY();

      var previousMode = g.SmoothingMode;
      g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

      for (int i = 0; i < targets.Count; i++)
      {
        if (!_tree.NodeBounds.TryGetValue(targets[i], out RectangleF r)) continue;

        PointF origin = new PointF(originX, baseY + i * ConnectorFanSpacing);
        PointF target = EdgePointToward(r, origin);
        if (float.IsNaN(target.X) || float.IsNaN(target.Y)) continue;

        using (var pen = new Pen(Color.DarkOrange, 2f))
        using (var arrow = new System.Drawing.Drawing2D.AdjustableArrowCap(5, 5))
        {
          pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
          pen.CustomEndCap = arrow;
          g.DrawLine(pen, origin, target);
        }

        // A dot at the start makes it read as "this text refers to that node"
        // rather than as a stray line crossing the canvas.
        using (var originDot = new SolidBrush(Color.DarkOrange))
          g.FillEllipse(originDot, origin.X - 3f, origin.Y - 3f, 6f, 6f);
      }

      g.SmoothingMode = previousMode;
    }

    /// <summary>
    /// Height in panel1's coordinates at which connectors leave the description
    /// panel: just below its header, level with the opening lines of the text.
    /// </summary>
    private float DescriptionAnchorY()
    {
      float headerHeight = lblDescriptionHeader != null ? lblDescriptionHeader.Height : 30f;
      return (panelDescription.Top - panel1.Top) + headerHeight + 14f;
    }

    /// <summary>
    /// Point on the border of <paramref name="r"/> that lies on the line from its
    /// centre towards <paramref name="toward"/>. Attaching the arrow here instead
    /// of always at the node's right edge keeps it pointing at the node from
    /// whichever direction the description panel happens to be.
    /// </summary>
    private static PointF EdgePointToward(RectangleF r, PointF toward)
    {
      float centerX = r.X + r.Width / 2f;
      float centerY = r.Y + r.Height / 2f;
      float dx = toward.X - centerX;
      float dy = toward.Y - centerY;

      if (Math.Abs(dx) < 0.01f && Math.Abs(dy) < 0.01f)
        return new PointF(centerX, centerY);

      // Scale the direction out until it first crosses one of the rectangle's sides.
      float scaleX = Math.Abs(dx) > 0.01f ? (r.Width / 2f) / Math.Abs(dx) : float.MaxValue;
      float scaleY = Math.Abs(dy) > 0.01f ? (r.Height / 2f) / Math.Abs(dy) : float.MaxValue;
      float scale = Math.Min(scaleX, scaleY);

      return new PointF(centerX + dx * scale, centerY + dy * scale);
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
        // Resuming from an earlier step jumps back to the latest one first.
        if (_history.IsBrowsing && _history.MoveTo(_history.Count - 1))
          ShowHistoryStep();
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
      // While looking at an earlier step, Next walks forward through history
      // first; only at the latest step does it ask the engine for a new one.
      if (_history.IsBrowsing)
      {
        _history.MoveTo(_history.Index + 1);
        ShowHistoryStep();
        return;
      }
      await ConsumeOneOutput();
    }

    private void btnPrevious_Click(object sender, EventArgs e)
    {
      PauseForHistory();
      if (_history.MoveTo(_history.Index - 1))
        ShowHistoryStep();
    }

    private void btnRestart_Click(object sender, EventArgs e)
    {
      PauseForHistory();
      if (_history.MoveTo(0))
        ShowHistoryStep();
    }

    // Going back while the animation runs would be overwritten on the next
    // tick, so stepping back pauses playback (the same as pressing pause).
    private void PauseForHistory()
    {
      animate = false;
    }

    /// <summary>Records what is on screen after a message as a step of the current operation.</summary>
    private void RecordHistoryStep(bool isNewStep)
    {
      if (_operationLabel == "") return; // tree creation, before any user operation
      var snapshot = new StepSnapshot(
        StepHistory.CloneNodes(nodeDictionary),
        txtDescription.Text,
        lblCurrentProcess.Text,
        _currentStep);
      bool wasBrowsing = _history.IsBrowsing;
      int browsedIndex = _history.Index;
      _history.Record(snapshot, isNewStep);
      if (wasBrowsing && !animate)
      {
        // Pausing lets the animation finish the message it was on; keep the
        // user on the earlier step they went back to instead of jumping ahead.
        _history.MoveTo(browsedIndex);
        ShowHistoryStep();
        return;
      }
      UpdateHistoryButtons();
    }

    /// <summary>Draws the history step at the current index, with its text and step number.</summary>
    private void ShowHistoryStep()
    {
      if (_history.IsBrowsing)
      {
        StepSnapshot step = _history.Current;
        GUINode? root = step.Nodes.Values.FirstOrDefault(node => node.IsRoot);
        if (root != null)
          _tree = new GUITree(root, panel1);
        txtDescription.Text = step.Narration;
        lblCurrentProcess.Text = step.CurrentProcess;
      }
      else if (_history.Count > 0)
      {
        // Back at the latest step: draw the live tree again.
        StepSnapshot latest = _history.Current;
        txtDescription.Text = latest.Narration;
        lblCurrentProcess.Text = latest.CurrentProcess;
        UpdateGUITreeFromNodes();
      }
      panel1.Invalidate();
      UpdateDescriptionHeader();
      UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
      bool canGoBack = _history.Index > 0;
      btnPrevious.Enabled = canGoBack;
      btnRestart.Enabled = canGoBack;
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
        if (outputBuffer.Count == 0)
          FinishOperation();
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

      // New tree: reset narration gate and node labels so #1 restarts from the first real insert.
      _userOperationStarted = false;
      StepDescriptions.ResetNodeLabels();
      txtDescription.Text = "";
      _history.Clear();
      UpdateHistoryButtons();
      // The old operation no longer exists, so its step counter goes too.
      _operationLabel = "";
      _currentStep = 0;
      _stepCount = 0;
      _operationDone = false;
      lblDescriptionHeader.Text = "What's happening"; // launch text, as set in Form1.Designer.cs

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

    private void cmbTreeType_SelectedIndexChanged(object sender, EventArgs e)
    {
      // B*Tree is not yet implemented — silently snap back.
      if (SelectedTreeType == TreeType.BStarTree)
      {
        cmbTreeType.SelectedIndex = 0;
        return;
      }
      // During InitializeComponent this fires before Form1_Load; skip the
      // reset here — Form1_Load calls InitializeBackend directly.
      if (!IsHandleCreated) return;
      btnSearchDeleteRange.Enabled = SelectedTreeType == TreeType.BTree;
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
      if (SelectedTreeType == TreeType.BTree)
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
      if (SelectedTreeType == TreeType.BTree)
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
      else if (SelectedTreeType == TreeType.BPlusTree)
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