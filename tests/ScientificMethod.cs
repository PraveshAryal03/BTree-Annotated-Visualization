/**
Desc: For making new unit tests using NUnit module.
Reference: https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-nunit
*/
using BTreeVisualization;
using NodeData;
using System.Threading.Tasks.Dataflow;

namespace Science
{
  /// <summary>
  /// Performance measurements for the B-tree engine: wall-clock time, memory,
  /// key count and node count for insertion, deletion and search. Written as
  /// CSV to the console. Originally for a CHEM 1100 scientific-method project.
  /// </summary>
  /// <remarks>
  /// Author: Tristan Anderson.
  ///
  /// DISABLED - DEADLOCKS. Triaged 8 October 2026 (Director). These are kept
  /// rather than deleted because the node-count column is the measurement we
  /// need to show that a B*Tree keeps nodes fuller than a B-tree. But they do
  /// not currently run, and re-enabling the [TestFixture] attributes without
  /// fixing the cause below will hang the test suite rather than fail it.
  ///
  /// Cause: in Setup(), the tree is constructed over an output BufferBlock
  /// with BoundedCapacity = 20, then 1,000,000 keys are inserted in a loop -
  /// but _Consumer, the task that drains that buffer, is only started AFTER
  /// the loop. Once ~20 status messages are queued, Insert blocks on a full
  /// buffer and nothing ever drains it. The deadlock happens in [SetUp], so
  /// it occurs for every test in the fixture regardless of the [TestCase]
  /// size, which is why the fixture attributes had to be commented out and
  /// not merely the test cases.
  ///
  /// To revive: start _Consumer before the seeding loop, and drive the
  /// seeding through _InputBuffer the way the test bodies do rather than
  /// calling _Tree.Insert directly. Also make _NumberOfKeys proportional to
  /// the [TestCase] size instead of a fixed 1,000,000, so a small benchmark
  /// does not seed a million keys first. ThreadTests had the same shape of
  /// problem and was reworked successfully in the same period - see
  /// tests/ThreadTest.cs for the pattern.
  ///
  /// Estimated effort: 4-6 hours. Tracked for the B*Tree comparison work.
  /// </remarks>
  // [TestFixture(3)]
  // [TestFixture(30)]
  // [TestFixture(300)]
  public partial class BenchMarkTests(int degree)
  {
    private BufferBlock<(NodeStatus status, long id, int numKeys, int[] keys
      , Person?[] contents, long altID, int altNumKeys, int[] altKeys
      , Person?[] altContents)> _OutputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 20 });
    private BufferBlock<(TreeCommand action, int key
      , Person? content)> _InputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 10 });
    private BTree<Person>? _Tree;
    Dictionary<int, string> _InsertedKeys = [];
    private readonly int _NumberOfKeys = 1000000;
    private Task? _Producer;
    private Task? _Consumer;

    /// <summary>
    /// NUnit setup for this class. 
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    [SetUp]
    public void Setup()
    {
      _OutputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 20 });
      _InputBuffer = new(new DataflowBlockOptions { BoundedCapacity = 10 });
      _InsertedKeys = [];
      _Tree = new(degree, _OutputBuffer);
      Random random = new();
      int key;
      for (int i = 0; i < _NumberOfKeys; i++)
      {
        do
        {
          key = random.Next(1, _NumberOfKeys * 10);
        } while (_InsertedKeys.ContainsKey(key));
        _Tree.Insert(key, new Person(key.ToString()));
        _InsertedKeys.Add(key, key.ToString());
      }
      _Consumer = Task.Run(async () =>
      {
        while (await _OutputBuffer.OutputAvailableAsync())
        {
          _OutputBuffer.Receive();
        }
      });
      _Producer = TreeProduce();
    }

    /// <summary>
    /// Task creation for the tree object.
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <returns>Task running the tree.</returns>
    private async Task TreeProduce()
    {
      while (await _InputBuffer.OutputAvailableAsync())
      {
        (TreeCommand action, int key, Person? content) = _InputBuffer.Receive();
        switch (action)
        {
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
          case TreeCommand.Tree:
            _Tree = new(key, _OutputBuffer);
            break;
          case TreeCommand.Insert:
            _Tree.Insert(key, content);
            break;
          case TreeCommand.Delete:
            _Tree.Delete(key);
            break;
          case TreeCommand.Search:
            _Tree.Search(key);
            break;
          case TreeCommand.Traverse:
            Console.Write(_Tree.Traverse());
            break;
          case TreeCommand.Close:
            _OutputBuffer.Complete();
            _InputBuffer.Complete();
            break;
          default:// Will close buffer upon receiving a bad TreeCommand.
            _InputBuffer.Complete();
            Console.Write("TreeCommand:{0} not recognized", action);
            break;
#pragma warning restore CS8604 // Possible null reference argument.
#pragma warning restore CS8602 // Dereference of a possibly null reference.
        }
      }
      _OutputBuffer.Complete();
      _InputBuffer.Complete();
    }

    /// <summary>
    /// Simply test insertion times
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <param name="x">Number of insertions</param>
    // [TestCase(1000)]
    // [TestCase(10000)]
    // [TestCase(100000)]
    public void InsertionTest(int x)
    {
      long memBefore = GC.GetTotalMemory(true);
      var watch = System.Diagnostics.Stopwatch.StartNew();
      Random random = new();
      int key;
      for (int i = 0; i < x; i++)
      {
        do
        {
          key = random.Next(1, _NumberOfKeys * 10);
        } while (_InsertedKeys.ContainsKey(key));
        _InputBuffer.SendAsync((TreeCommand.Insert, key
          , new Person(key.ToString())));
        _InsertedKeys.Add(key, key.ToString());
      }
      _InputBuffer.SendAsync((TreeCommand.Close, 0, null));
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      _Producer.Wait();
#pragma warning restore CS8602 // Dereference of a possibly null reference.
      watch.Stop();
      long memAfter = GC.GetTotalMemory(true);
      long elapsedMs = watch.ElapsedMilliseconds;
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      long keyCount = _Tree.KeyCount();
      int nodeCount = _Tree.NodeCount();
      Console.Write($"{System.Reflection.MethodBase.GetCurrentMethod().Name},{_Tree._Degree},{x},{elapsedMs},{Math.Abs(memBefore - memAfter)},{keyCount},{nodeCount}");
#pragma warning restore CS8602 // Dereference of a possibly null reference.
    }

    /// <summary>
    /// Simply test deletion times
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <param name="x">Number of deletions</param>
    // [TestCase(1000)]
    // [TestCase(10000)]
    // [TestCase(100000)]
    public void DeletionTest(int x)
    {
      long memBefore = GC.GetTotalMemory(true);
      var watch = System.Diagnostics.Stopwatch.StartNew();
      int key;
      Random random = new();
      for (int i = 0; i < x; i++)
      {
        key = _InsertedKeys.ElementAt(random.Next(0, _InsertedKeys.Count)).Key;
        _InputBuffer.SendAsync((TreeCommand.Delete, key, null));
        _InsertedKeys.Remove(key);
      }
      _InputBuffer.SendAsync((TreeCommand.Close, 0, null));
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      _Producer.Wait();
#pragma warning restore CS8602 // Dereference of a possibly null reference.
      watch.Stop();
      long memAfter = GC.GetTotalMemory(true);
      long elapsedMs = watch.ElapsedMilliseconds;
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      long keyCount = _Tree.KeyCount();
      int nodeCount = _Tree.NodeCount();
      Console.Write($"{System.Reflection.MethodBase.GetCurrentMethod().Name},{_Tree._Degree},{x},{elapsedMs},{Math.Abs(memBefore - memAfter)},{keyCount},{nodeCount}");
#pragma warning restore CS8602 // Dereference of a possibly null reference.
    }


    /// <summary>
    /// Simply test deletion times
    /// </summary>
    /// <remarks>Author: Tristan Anderson</remarks>
    /// <param name="x">Number of searches</param>
    // [TestCase(1000)]
    // [TestCase(10000)]
    // [TestCase(100000)]
    public void SearchTest(int x)
    {
      long memBefore = GC.GetTotalMemory(true);
      var watch = System.Diagnostics.Stopwatch.StartNew();
      int key;
      Random random = new();
      for (int i = 0; i < x; i++)
      {
        key = _InsertedKeys.ElementAt(random.Next(0, _InsertedKeys.Count)).Key;
        _InputBuffer.SendAsync((TreeCommand.Search, key, null));
        _InsertedKeys.Remove(key);
      }
      _InputBuffer.SendAsync((TreeCommand.Close, 0, null));
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      _Producer.Wait();
#pragma warning restore CS8602 // Dereference of a possibly null reference.
      watch.Stop();
      long memAfter = GC.GetTotalMemory(true);
      long elapsedMs = watch.ElapsedMilliseconds;
#pragma warning disable CS8602 // Dereference of a possibly null reference.
      long keyCount = _Tree.KeyCount();
      int nodeCount = _Tree.NodeCount();
      Console.Write($"{System.Reflection.MethodBase.GetCurrentMethod().Name},{_Tree._Degree},{x},{elapsedMs},{Math.Abs(memBefore - memAfter)},{keyCount},{nodeCount}");
#pragma warning restore CS8602 // Dereference of a possibly null reference.
    }
  }
}