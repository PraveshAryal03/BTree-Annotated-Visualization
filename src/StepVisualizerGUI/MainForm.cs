using BTreeStepper;

namespace StepVisualizerGUI
{
  /// <summary>
  /// Main window: input bar on top, tree in the middle, history and steps on the
  /// right, narration and step controls at the bottom. The form never changes
  /// the tree itself; it only chooses which recorded Step of the Timeline to show.
  /// </summary>
  public sealed class MainForm : Form
  {
    private const int DefaultOrder = 3;

    private readonly InputBar _inputBar;
    private readonly TreeCanvas _canvas = new() { Dock = DockStyle.Fill };
    private readonly ListBox _historyList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly ListBox _stepsList = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
    private readonly NarrationPanel _narration = new() { Dock = DockStyle.Fill };
    private readonly Button _restartButton = NavButton("⏮ Restart");
    private readonly Button _backButton = NavButton("◀ Previous");
    private readonly Button _nextButton = NavButton("Next step ▶");
    private readonly Button _endButton = NavButton("Skip to end ⏭");
    private readonly Button _playButton = NavButton("▶ Auto-play");
    private bool _playing;
    private readonly TrackBar _speed = new()
    {
      Minimum = 300, Maximum = 3000, Value = 1800, Width = 120, TickStyle = TickStyle.None,
    };
    private readonly System.Windows.Forms.Timer _timer = new();

    private Timeline _timeline = new(new Rules(DefaultOrder));
    private bool _updatingLists;
    private int _shownOpIndex = -2;
    private int _shownOpCount = -1;

    public MainForm()
    {
      Text = "B-Tree Step-by-Step Visualizer";
      Font = new Font(Theme.FontFamily, 10);
      BackColor = Theme.Window;
      ClientSize = new Size(1250, 800);
      MinimumSize = new Size(900, 600);
      KeyPreview = true;

      _inputBar = new InputBar(_timeline.Rules);
      BuildLayout();
      WireEvents();
      _narration.SetRules(_timeline.Rules);
      Refresh_();
    }

    public Timeline Timeline => _timeline;

    protected override void Dispose(bool disposing)
    {
      if (disposing)
        _timer.Dispose();
      base.Dispose(disposing);
    }

    // ---- layout ----------------------------------------------------------

    private void BuildLayout()
    {
      var sidebar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
      sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
      sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
      sidebar.Controls.Add(BoldLabel("History (click to revisit)"));
      sidebar.Controls.Add(_historyList);
      sidebar.Controls.Add(BoldLabel("Steps in this operation"));
      sidebar.Controls.Add(_stepsList);

      var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
      split.Panel1.Controls.Add(_canvas);
      split.Panel2.Controls.Add(sidebar);
      // Sizes can only be applied once the container has its real width.
      Shown += (_, _) =>
      {
        split.Panel2MinSize = 260;
        int maxDistance = split.Width - split.Panel2MinSize - split.SplitterWidth;
        if (maxDistance > split.Panel1MinSize)
          split.SplitterDistance = Math.Clamp(split.Width - 340, split.Panel1MinSize, maxDistance);
      };

      var navBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
      navBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      navBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      var left = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
      left.Controls.AddRange(new Control[] { _restartButton, _backButton, _nextButton, _endButton });
      var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
      right.Controls.AddRange(new Control[] { _playButton, AutoLabel("slow"), _speed, AutoLabel("fast") });
      navBar.Controls.Add(left, 0, 0);
      navBar.Controls.Add(right, 1, 0);
      _nextButton.Font = new Font(Theme.FontFamily, 10, FontStyle.Bold);

      var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
      // A fixed-percentage column keeps long narration wrapping instead of widening the window.
      root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      root.Controls.Add(_inputBar);
      root.Controls.Add(split);
      root.Controls.Add(_narration);
      root.Controls.Add(navBar);
      Controls.Add(root);
    }

    private static Label AutoLabel(string text) =>
      new() { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 3) };

    private static Label BoldLabel(string text) =>
      new() { Text = text, AutoSize = true, Font = new Font(Theme.FontFamily, 9.5f, FontStyle.Bold) };

    private static Button NavButton(string text) =>
      new() { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };

    private void WireEvents()
    {
      _inputBar.OperationRequested += RunOperation;
      _inputBar.RangeRequested += RunRangeOperation;
      _inputBar.RulesRequested += ChangeRules;
      _inputBar.ClearRequested += ClearTree;
      _restartButton.Click += (_, _) => MoveTo(_timeline.ToOperationStart());
      _backButton.Click += (_, _) => MoveTo(_timeline.Back());
      _nextButton.Click += (_, _) => MoveTo(_timeline.Forward());
      _endButton.Click += (_, _) => MoveTo(_timeline.ToOperationEnd());
      _playButton.Click += (_, _) => SetPlaying(!_playing);
      _speed.ValueChanged += (_, _) => _timer.Interval = SpeedToInterval();
      _timer.Interval = SpeedToInterval();
      _timer.Tick += (_, _) => AutoStep();
      _historyList.SelectedIndexChanged += (_, _) =>
      {
        if (!_updatingLists && _historyList.SelectedIndex >= 0)
          MoveTo(_timeline.GoTo(_historyList.SelectedIndex, 0));
      };
      _stepsList.SelectedIndexChanged += (_, _) =>
      {
        if (!_updatingLists && _stepsList.SelectedIndex >= 0 && _timeline.OpIndex >= 0)
          MoveTo(_timeline.GoTo(_timeline.OpIndex, _stepsList.SelectedIndex));
      };
    }

    /// <summary>Left/Right arrows step back/forward, unless a control that uses
    /// arrow keys itself (text box, combo box, slider, list) has focus.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
      bool controlUsesArrows = ActiveControl is TextBoxBase or ComboBox or TrackBar or ListBox;
      if (!controlUsesArrows && (keyData == Keys.Right || keyData == Keys.Left))
      {
        MoveTo(keyData == Keys.Right ? _timeline.Forward() : _timeline.Back());
        return true;
      }
      return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- actions ---------------------------------------------------------

    public void RunOperation(string kind, string text)
    {
      List<int> keys;
      try
      {
        keys = KeyParser.Parse(text);
      }
      catch (FormatException error)
      {
        _inputBar.ShowError(error.Message);
        return;
      }
      AddOperations(keys.Select(key => (Func<Timeline, Operation>)(t => kind switch
      {
        "insert" => StepAlgorithms.Insert(t.LatestTree, key, t.Rules),
        "delete" => StepAlgorithms.Delete(t.LatestTree, key, t.Rules),
        "search" => StepAlgorithms.Search(t.LatestTree, key, t.Rules),
        _ => throw new ArgumentException($"Unknown operation '{kind}'.", nameof(kind)),
      })));
    }

    /// <summary>"search range": one walk through the range. "delete range": that
    /// walk, followed by one delete per key it found.</summary>
    public void RunRangeOperation(string kind, string fromText, string toText)
    {
      int low, high;
      try
      {
        (low, high) = KeyParser.ParseRange(fromText, toText);
      }
      catch (FormatException error)
      {
        _inputBar.ShowError(error.Message);
        return;
      }
      var steps = new List<Func<Timeline, Operation>>
      {
        t => StepAlgorithms.RangeSearch(t.LatestTree, low, high, t.Rules),
      };
      if (kind == "delete range")
      {
        List<int> doomed = StepAlgorithms.KeysInRange(_timeline.LatestTree, low, high, _timeline.Rules);
        if (doomed.Count == 0)
        {
          _inputBar.ShowError($"There are no keys between {low} and {high} to delete.");
          return;
        }
        steps.AddRange(doomed.Select(key =>
          (Func<Timeline, Operation>)(t => StepAlgorithms.Delete(t.LatestTree, key, t.Rules))));
      }
      AddOperations(steps);
    }

    /// <summary>Run each operation on the latest tree, then show the first new step.</summary>
    private void AddOperations(IEnumerable<Func<Timeline, Operation>> operations)
    {
      _inputBar.ClearInputs();
      StopPlaying();
      int firstNew = _timeline.Operations.Length;
      Timeline timeline = _timeline;
      foreach (Func<Timeline, Operation> run in operations)
        timeline = timeline.Add(run(timeline));
      MoveTo(timeline.GoTo(firstNew, 0));
    }

    public void MoveTo(Timeline timeline)
    {
      _timeline = timeline;
      Refresh_();
    }

    public void ChangeRules(Rules rules)
    {
      if (!_timeline.Operations.IsEmpty
          && !Confirm("Changing the tree type or order starts a new, empty tree. Continue?"))
      {
        _inputBar.ShowRules(_timeline.Rules);
        return;
      }
      Reset(rules);
    }

    private void ClearTree()
    {
      if (!_timeline.Operations.IsEmpty && Confirm("Remove every key and the history?"))
        Reset(_timeline.Rules);
    }

    private void Reset(Rules rules)
    {
      StopPlaying();
      _timeline = new Timeline(rules);
      _shownOpIndex = -2;
      _shownOpCount = -1;
      _inputBar.ShowRules(rules);
      _inputBar.ClearInputs();
      _narration.SetRules(rules);
      Text = rules.IsBPlus ? "B+ Tree Step-by-Step Visualizer" : "B-Tree Step-by-Step Visualizer";
      Refresh_();
    }

    private bool Confirm(string question) =>
      MessageBox.Show(this, question, "Please confirm", MessageBoxButtons.YesNo,
        MessageBoxIcon.Question) == DialogResult.Yes;

    private int SpeedToInterval() => _speed.Maximum + _speed.Minimum - _speed.Value;

    private void SetPlaying(bool playing)
    {
      _playing = playing;
      _playButton.Text = playing ? "⏸ Pause" : "▶ Auto-play";
      if (playing) _timer.Start(); else _timer.Stop();
      _playButton.Enabled = _timeline.CanGoForward || playing;
    }

    private void StopPlaying() => SetPlaying(false);

    private void AutoStep()
    {
      if (_timeline.CanGoForward)
        MoveTo(_timeline.Forward());
      else
        StopPlaying();
    }

    // ---- redraw ----------------------------------------------------------

    private void Refresh_()
    {
      Timeline t = _timeline;
      Operation? op = t.CurrentOperation;
      string counter = op is null ? "" :
        $"Operation {t.OpIndex + 1} of {t.Operations.Length}: {op.Name}   ·   " +
        $"Step {t.StepIndex + 1} of {op.Steps.Length}";
      _canvas.ShowStep(t.CurrentStep, t.Rules.Kind);
      _narration.ShowStep(t.CurrentStep, counter);
      RefreshLists(t);

      _restartButton.Enabled = op is not null;
      _endButton.Enabled = op is not null;
      _backButton.Enabled = t.CanGoBack;
      _nextButton.Enabled = t.CanGoForward;
      _playButton.Enabled = t.CanGoForward || _playing;
    }

    private void RefreshLists(Timeline t)
    {
      _updatingLists = true;
      try
      {
        if (t.Operations.Length != _shownOpCount)
        {
          _historyList.Items.Clear();
          for (int i = 0; i < t.Operations.Length; i++)
            _historyList.Items.Add($"{i + 1}. {t.Operations[i].Name}");
          _shownOpCount = t.Operations.Length;
        }
        _historyList.SelectedIndex = t.OpIndex;

        if (t.OpIndex != _shownOpIndex)
        {
          _stepsList.Items.Clear();
          Operation? op = t.CurrentOperation;
          for (int i = 0; op is not null && i < op.Steps.Length; i++)
            _stepsList.Items.Add($"{i + 1}. {op.Steps[i].Title}");
          _shownOpIndex = t.OpIndex;
        }
        _stepsList.SelectedIndex = t.CurrentOperation is null ? -1 : t.StepIndex;
      }
      finally
      {
        _updatingLists = false;
      }
    }
  }
}
