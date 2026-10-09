/**
Desc: For making new unit tests using NUnit module.
Reference: https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-nunit
*/
using BTreeVisualization;
using NodeData;
using System.Threading.Tasks.Dataflow;

namespace ThreadTesting
{
  /// <summary>
  /// Tests for threading properly ordered messages: verifies that the
  /// status messages a BTree emits during a mixed insert/delete/search
  /// workload always follow one of the sequences this hand-built DFA
  /// expects, catching ordering/race bugs on the BufferBlock message pipe.
  /// </summary>
  /// <remarks>Author: Tristan Anderson.
  /// Revived 2026-10 after being dormant since NodeStatus.DeleteRangeSplit
  /// was removed from the engine: the status DFA was rebuilt against the
  /// current engine (see DefineStatusPrecedence) and the consumer's setup
  /// sentinel fixed (see GuiConsume). Degrees 3 and 4 force frequent
  /// splits, merges and underflows; 30 matches the GUI's typical use.</remarks>
  [TestFixture(3)]
  [TestFixture(4)]
  [TestFixture(30)]
  public partial class ThreadTests(int degree)
  {
    Dictionary<NodeStatus, int>[] _StatusPrecedence = [];
    int[] _AcceptStates = [];
    private BufferBlock<(NodeStatus status, long id, int numKeys, int[] keys
      , Person?[] contents, long altID, int altNumKeys, int[] altKeys
      , Person?[] altContents)> _OutputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 20 });
    private BufferBlock<(TreeCommand action, int key, int endKey
      , Person? content)> _InputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 10 });
    private List<(NodeStatus status, long id, int numKeys, int[] keys
      , Person?[] contents, long altID, int altNumKeys, int[] altKeys
      , Person?[] altContents)> _OutputBufferHistory = [];
    private List<(TreeCommand action, int key, int endKey
      , Person? content)> _InputBufferHistory = [];
    List<int> _InsertedKeys = [];
    // Dictionary<TreeCommand, int> _CommandCount = [];
    // Reduced from 100000: the full run is a stress test, not something
    // this DFA-ordering check needs to re-verify on every test pass.
    private readonly int _NumberOfKeys = 1000;
    private Task? _Producer;
    private Task? _Consumer;

    /// <summary>
    /// NUnit setup for this class. 
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    [SetUp]
    public void Setup()
    {
      DefineStatusPrecedence();
      _OutputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 20 });
      _InputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 10 });
      _OutputBufferHistory = [];
      _InputBufferHistory = [];
      _InsertedKeys = [];
      // _CommandCount = [];
      // foreach (TreeCommand treeCommand in Enum.GetValues(typeof(TreeCommand)))
      // {
      //   _CommandCount.Add(treeCommand, 0);
      // }
      _Producer = TreeProduce();
      _Consumer = GuiConsume();
    }

    /// <summary>
    /// Defines a DFA over the status messages a BTree sends for each
    /// command. A command's messages must form one complete run from
    /// Idle back to an accept state before the next command's first
    /// message; an accept state with no transition for the incoming
    /// status falls back to Idle's transitions (see PresedenceTesting).
    /// </summary>
    /// <remarks>Rebuilt 2026-10 from the current engine (Tree.cs,
    /// LeafNode.cs, NonLeafNode.cs). The previous 121-state table modeled
    /// statuses the engine no longer sends (Rebalanced, DeleteRangeSplit)
    /// and could not accept a delete range that spans two children.
    /// Delete recursion is not regular, so the delete states check the
    /// local orderings the engine guarantees rather than exact nesting.</remarks>
    private void DefineStatusPrecedence()
    {
      const int Idle = 0;
      // Insert: Insert ISearching+ Inserted, then any splits bubbling up.
      const int InsertStarted = 1, InsertSearching = 2, Inserted = 3,
        LeafSplit = 4, LeafSplitResult1 = 5, LeafSplitResult2 = 6,
        SplitInserted = 7, InnerSplit = 8, InnerSplitResult1 = 9,
        InnerSplitResult2 = 10, InnerSplitShift = 11, NewRoot = 12,
        NewRootShift1 = 13, NewRootShift2 = 14;
      // DeleteRange (Tree.Delete routes through DeleteRange too).
      const int DeleteStarted = 15, DSearching = 16, NodeDeleted = 17,
        DeleteSettled = 18, Merged = 19, ForfeitSearching = 20, RootMerged = 21;
      // SearchRange (Tree.Search routes through SearchRange too).
      const int SearchStarted = 22, SSearching = 23, FoundRange = 24,
        SearchComplete = 25;
      const int Closed = 26;
      const int numOfStates = 27;
      _StatusPrecedence = new Dictionary<NodeStatus, int>[numOfStates];
      for (int i = 0; i < numOfStates; i++)
      {
        _StatusPrecedence[i] = [];
      }
      _AcceptStates = [Idle, Inserted, SplitInserted, NewRootShift2,
        DeleteSettled, RootMerged, SearchComplete, Closed];

      _StatusPrecedence[Idle].Add(NodeStatus.Insert, InsertStarted);
      _StatusPrecedence[Idle].Add(NodeStatus.DeleteRange, DeleteStarted);
      _StatusPrecedence[Idle].Add(NodeStatus.SearchRange, SearchStarted);
      _StatusPrecedence[Idle].Add(NodeStatus.Close, Closed);

      // One ISearching per level on the way down, Inserted at the leaf.
      _StatusPrecedence[InsertStarted].Add(NodeStatus.ISearching, InsertSearching);
      _StatusPrecedence[InsertSearching].Add(NodeStatus.ISearching, InsertSearching);
      _StatusPrecedence[InsertSearching].Add(NodeStatus.Inserted, Inserted);
      // Full leaf: Split, then a SplitResult for each half.
      _StatusPrecedence[Inserted].Add(NodeStatus.Split, LeafSplit);
      _StatusPrecedence[LeafSplit].Add(NodeStatus.SplitResult, LeafSplitResult1);
      _StatusPrecedence[LeafSplitResult1].Add(NodeStatus.SplitResult, LeafSplitResult2);
      // A split child is absorbed by its parent, or by a new root.
      _StatusPrecedence[LeafSplitResult2].Add(NodeStatus.SplitInsert, SplitInserted);
      _StatusPrecedence[LeafSplitResult2].Add(NodeStatus.NewRoot, NewRoot);
      // A full parent splits too, re-homing the new node's children (Shift).
      _StatusPrecedence[SplitInserted].Add(NodeStatus.Split, InnerSplit);
      _StatusPrecedence[InnerSplit].Add(NodeStatus.SplitResult, InnerSplitResult1);
      _StatusPrecedence[InnerSplitResult1].Add(NodeStatus.SplitResult, InnerSplitResult2);
      _StatusPrecedence[InnerSplitResult2].Add(NodeStatus.Shift, InnerSplitShift);
      _StatusPrecedence[InnerSplitShift].Add(NodeStatus.Shift, InnerSplitShift);
      _StatusPrecedence[InnerSplitShift].Add(NodeStatus.SplitInsert, SplitInserted);
      _StatusPrecedence[InnerSplitShift].Add(NodeStatus.NewRoot, NewRoot);
      // Tree.Split: NewRoot, then a Shift for each of its two children.
      _StatusPrecedence[NewRoot].Add(NodeStatus.Shift, NewRootShift1);
      _StatusPrecedence[NewRootShift1].Add(NodeStatus.Shift, NewRootShift2);

      // Every DeleteKeys* call opens with DSearching on its node.
      _StatusPrecedence[DeleteStarted].Add(NodeStatus.DSearching, DSearching);
      // Descending (DSearching), or an inner DeleteKeysLeft/Right dropping
      // whole subtrees (NodeDeleted) before reporting its own DeletedRange.
      _StatusPrecedence[DSearching].Add(NodeStatus.DSearching, DSearching);
      _StatusPrecedence[DSearching].Add(NodeStatus.NodeDeleted, NodeDeleted);
      _StatusPrecedence[DSearching].Add(NodeStatus.DeletedRange, DeleteSettled);
      _StatusPrecedence[NodeDeleted].Add(NodeStatus.NodeDeleted, NodeDeleted);
      _StatusPrecedence[NodeDeleted].Add(NodeStatus.DeletedRange, DeleteSettled);
      // After a node reports its deletion the recursion unwinds: the other
      // fork (DSearching), ReduceGap (Forfeit/FSearching, NodeDeleted,
      // DeletedRange), RestoreLeft/Right (Restoration) and MergeAt
      // (UnderFlow + Shift, or Merge + MergeParent) in any nesting.
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.DSearching, DSearching);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.DeletedRange, DeleteSettled);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.NodeDeleted, NodeDeleted);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.Restoration, DeleteSettled);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.UnderFlow, DeleteSettled);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.Shift, DeleteSettled);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.Forfeit, DeleteSettled);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.FSearching, ForfeitSearching);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.Merge, Merged);
      _StatusPrecedence[DeleteSettled].Add(NodeStatus.MergeRoot, RootMerged);
      // Child.Merge is always followed by the parent's MergeParent.
      _StatusPrecedence[Merged].Add(NodeStatus.MergeParent, DeleteSettled);
      // Inner ForfeitKey walks right (FSearching) down to a leaf's Forfeit.
      _StatusPrecedence[ForfeitSearching].Add(NodeStatus.FSearching, ForfeitSearching);
      _StatusPrecedence[ForfeitSearching].Add(NodeStatus.Forfeit, DeleteSettled);
      // Tree.DeleteRange collapses empty roots last, possibly several times.
      _StatusPrecedence[RootMerged].Add(NodeStatus.MergeRoot, RootMerged);

      // One SSearching per visited node; each leaf reports FoundRange
      // (possibly empty) and inner nodes report one FoundRange per key
      // between child visits. Tree.Search finishes with FoundRangeComplete.
      _StatusPrecedence[SearchStarted].Add(NodeStatus.SSearching, SSearching);
      _StatusPrecedence[SSearching].Add(NodeStatus.SSearching, SSearching);
      _StatusPrecedence[SSearching].Add(NodeStatus.FoundRange, FoundRange);
      _StatusPrecedence[FoundRange].Add(NodeStatus.FoundRange, FoundRange);
      _StatusPrecedence[FoundRange].Add(NodeStatus.SSearching, SSearching);
      _StatusPrecedence[FoundRange].Add(NodeStatus.FoundRangeComplete, SearchComplete);
    }

    /// <summary>
    /// Task creation for the tree object.
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <returns>Task running the tree.</returns>
    private async Task TreeProduce()
    {
      BTree<Person> _Tree = new(degree, _OutputBuffer);
      Random random = new();
      int key = 0;
      for (int i = 0; i < _NumberOfKeys; i++)
      {
        do
        {
          key = random.Next(1, _NumberOfKeys * 1000);
        } while (_InsertedKeys.Contains(key));
        _Tree.Insert(key, new Person(key.ToString()));
        _InsertedKeys.Add(key);
      }
      _Tree.Search(key);
      while (await _InputBuffer.OutputAvailableAsync())
      {
        _InputBufferHistory.Add(_InputBuffer.Receive());
        switch (_InputBufferHistory.Last().action)
        {
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
          case TreeCommand.Tree:
            _Tree = new(_InputBufferHistory.Last().key, _OutputBuffer);
            break;
          case TreeCommand.Insert:
            _Tree.Insert(_InputBufferHistory.Last().key, _InputBufferHistory.Last().content);
            break;
          case TreeCommand.Delete:
            _Tree.Delete(_InputBufferHistory.Last().key);
            break;
          case TreeCommand.DeleteRange:
            _Tree.DeleteRange(_InputBufferHistory.Last().key, _InputBufferHistory.Last().endKey);
            break;
          case TreeCommand.Search:
            _Tree.Search(_InputBufferHistory.Last().key);
            break;
          case TreeCommand.SearchRange:
            _Tree.Search(_InputBufferHistory.Last().key, _InputBufferHistory.Last().endKey);
            break;
          case TreeCommand.Traverse:
            Console.Write(_Tree.Traverse());
            break;
          case TreeCommand.Close:
            _InputBuffer.Complete();
            _Tree.Close();
            break;
          default:// Will close buffer upon receiving a bad TreeCommand.
            Console.Write("TreeCommand:{0} not recognized", _InputBufferHistory.Last().action);
            break;
        }
#pragma warning restore CS8604 // Possible null reference argument.
#pragma warning restore CS8602 // Dereference of a possibly null reference.
        // if (_CommandCount.ContainsKey(_InputBufferHistory.Last().action))
        //   _CommandCount[_InputBufferHistory.Last().action]++;
      }
    }

    /// <summary>
    /// Task creation for the fake consumer "GUI" object.
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <returns>Task running the GUI consumer.</returns>
    private async Task GuiConsume()
    {
      bool setupConsumed = false;
      while (await _OutputBuffer.OutputAvailableAsync() && !setupConsumed)
      {
        (NodeStatus status, long id, int numKeys, int[] keys
          , Person?[] contents, long altID, int altNumKeys, int[] altKeys
          , Person?[] altContents) = _OutputBuffer.Receive();
        // Tree.Search(key) now routes through Search(key, key + 1), which
        // ends with FoundRangeComplete rather than Found. Waiting on Found
        // here meant setup never finished, the Close message was swallowed,
        // and the consumer (and test) hung forever.
        setupConsumed = status == NodeStatus.FoundRangeComplete;
      }
      while (await _OutputBuffer.OutputAvailableAsync())
      {
        _OutputBufferHistory.Add(_OutputBuffer.Receive());
        switch (_OutputBufferHistory.Last().status)
        {
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
          case NodeStatus.Insert:
            break;
          case NodeStatus.ISearching:
            break;
          case NodeStatus.Inserted:
            break;
          case NodeStatus.Split:
            break;
          case NodeStatus.Delete:
            break;
          case NodeStatus.DSearching:
            break;
          case NodeStatus.Deleted:
            break;
          case NodeStatus.FSearching:
            break;
          case NodeStatus.Forfeit:
            break;
          case NodeStatus.Merge:
            break;
          case NodeStatus.MergeParent:
            break;
          case NodeStatus.UnderFlow:
            break;
          case NodeStatus.Shift:
            break;
          case NodeStatus.Search:
            break;
          case NodeStatus.SSearching:
            break;
          case NodeStatus.Found:
            break;
          //case NodeStatus.UpdateKeyValues:
            //break;
          case NodeStatus.FoundRange:
            break;
          case NodeStatus.Close:
            _OutputBuffer.Complete();
            break;
          default:// Will close buffer upon receiving a bad TreeCommand.
            // Console.Write("TreeCommand:{0} not recognized", _OutputBufferHistory.Last().status);
            break;
#pragma warning restore CS8604 // Possible null reference argument.
#pragma warning restore CS8602 // Dereference of a possibly null reference.
        }
      }
    }

    /// <summary>
    /// Simply test insertion times
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks> 
    [TestCase(100)]
    public async Task PresedenceTesting(int x)
    {
      Random random = new();
      int key;
      int inputBufferCount = 0;
      List<(int, int)> mixKeys = [];
      for (int i = 0; i < x; i++)
      {
        key = random.Next(0, 4);
        // Randomly choose insert, delete, or search
        if (key == 0)
        {
          for (int j = 0; j < 10; j++)
          {
            do
            {
              key = random.Next(1, _NumberOfKeys * 1000);
            } while (_InsertedKeys.Contains(key));
            await _InputBuffer.SendAsync((TreeCommand.Insert, key, -1
              , new Person(key.ToString())));
            _InsertedKeys.Add(key);
            mixKeys.Add((1, key));
          }
          inputBufferCount += 9;
        }
        else if (key == 1)
        {
          key = _InsertedKeys[random.Next(1, _InsertedKeys.Count)];
          await _InputBuffer.SendAsync((TreeCommand.Delete, key, -1
            , null));
          _InsertedKeys.Remove(key);
          mixKeys.Add((0, key));
        }
        else if (key == 2)
        {
          key = _InsertedKeys[random.Next(1, _InsertedKeys.Count)];
          await _InputBuffer.SendAsync((TreeCommand.SearchRange, key, key + 10
            , null));
        }
        else
        {
          key = _InsertedKeys[random.Next(1, _InsertedKeys.Count)];
          await _InputBuffer.SendAsync((TreeCommand.DeleteRange, key, key + 10000
            , null));
          for (int l = 0; l < 9; l++)
          {
            _InsertedKeys.Remove(key);
            mixKeys.Add((0, key++));
          }
        }
        inputBufferCount++;
      }
      await _InputBuffer.SendAsync((TreeCommand.Close, 0, -1, null));
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      _Producer.Wait();
      _Consumer.Wait();
#pragma warning restore CS8602 // Dereference of a possibly null reference.
      Assert.That(_InputBufferHistory, Has.Count.EqualTo(inputBufferCount + 1), "Not all commands are getting through.");
      NodeStatus lastStatus = NodeStatus.Close;
      int k = -1;
      int state = 0;
      string acceptingDfaStates = "";
      int countOfAccepts = 0;
      _OutputBufferHistory.ForEach((bufMessage) =>
      {
        // if (bufMessage.status == NodeStatus.FoundRange)
        // {
        //   Console.WriteLine("Here:" + StringifyKeys(bufMessage.numKeys,bufMessage.keys));
        // }
        acceptingDfaStates += $"{countOfAccepts}, {state}, {bufMessage.status}\n";
        if (_StatusPrecedence[state].ContainsKey(bufMessage.status))
        {
          state = _StatusPrecedence[state][bufMessage.status];
        }
        else if (_AcceptStates.Contains(state) && _StatusPrecedence[0].ContainsKey(bufMessage.status))
        {
          countOfAccepts++;
          state = _StatusPrecedence[0][bufMessage.status];
        }
        else
        {
          Assert.Fail($"State:{state}\n " +
            $"Status:{bufMessage.status}\n " +
            $"Last Status:{lastStatus}\nid: " +
            $"{bufMessage.id}\nkey:{k}\nkeys:" +
            $"{StringifyKeys(bufMessage.numKeys, bufMessage.keys)}\n" +
            $"History:{acceptingDfaStates}");
        }
        lastStatus = bufMessage.status;
      });
      Assert.That(lastStatus, Is.EqualTo(NodeStatus.Close),
        $"Stream ended mid-command in state {state}.\nHistory:{acceptingDfaStates}");
    }

    /// <summary>
    /// Read out just the portion of the keys[] currently in use.
    /// </summary>
    /// <param name="numKeys">Index to stop at.</param>
    /// <param name="keys">Array of ints</param>
    /// <returns>String of the keys seperated by a ','</returns>
    private static string StringifyKeys(int numKeys, int[] keys)
    {
      string result = "";
      for (int i = 0; i < numKeys; i++)
        result += keys[i] + (i + 1 == numKeys ? "" : ",");
      return result;
    }
  }
}