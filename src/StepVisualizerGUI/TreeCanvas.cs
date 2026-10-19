using System.Drawing.Drawing2D;
using BTreeStepper;

namespace StepVisualizerGUI
{
  /// <summary>
  /// Draws one Step: the tree snapshot plus its highlights and the arrow.
  /// Everything is drawn from the same layout boxes, so the arrow always sits
  /// on the node that is highlighted.
  /// </summary>
  internal sealed class TreeCanvas : Panel
  {
    private const float ArrowGap = 8;
    private const float ArrowSize = 22;
    private const float Margin_ = 30;
    private const float TopRoom = 60; // space above the root for the arrow and its label
    private const float MaxZoom = 1.4f;

    private readonly Font _keyFont = new(Theme.FontFamily, 12, FontStyle.Bold);
    private readonly Font _labelFont = new(Theme.FontFamily, 9, FontStyle.Bold);
    private readonly Font _emptyFont = new(Theme.FontFamily, 13);
    private readonly StringFormat _centered = new()
    {
      Alignment = StringAlignment.Center,
      LineAlignment = StringAlignment.Center,
    };
    private Step? _step;
    private TreeKind _kind;

    public TreeCanvas()
    {
      DoubleBuffered = true;
      ResizeRedraw = true;
      BackColor = Theme.Background;
      BorderStyle = BorderStyle.FixedSingle;
    }

    public void ShowStep(Step? step, TreeKind kind)
    {
      _step = step;
      _kind = kind;
      Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
      base.OnPaint(e);
      Graphics g = e.Graphics;
      g.SmoothingMode = SmoothingMode.AntiAlias;
      g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

      if (_step?.Tree is null)
      {
        using var brush = new SolidBrush(Theme.MutedText);
        g.DrawString("The tree is empty.\nType a number and press Insert.", _emptyFont, brush,
          ClientRectangle, _centered);
        return;
      }

      Dictionary<NodePath, NodeBox> boxes = TreeLayout.Compute(_step.Tree);
      FitToPanel(g, boxes.Values);
      DrawEdges(g, boxes, _step);
      if (_kind == TreeKind.BPlusTree)
        DrawLeafLinks(g, _step.Tree, boxes, _step.LinkTo);
      foreach ((NodePath path, NodeBox box) in boxes)
        DrawNode(g, path, box, _step);
      if (_step.Focus is not null && boxes.TryGetValue(_step.Focus, out NodeBox? focusBox))
        DrawArrow(g, focusBox, _step.Warn.Contains(_step.Focus));
    }

    private void FitToPanel(Graphics g, IEnumerable<NodeBox> boxes)
    {
      float left = boxes.Min(b => b.X) - Margin_;
      float right = boxes.Max(b => b.X + b.Width) + Margin_;
      float top = -TopRoom - Margin_;
      float bottom = boxes.Max(b => b.Bottom) + Margin_;
      float width = right - left, height = bottom - top;
      float scale = Math.Min(Math.Min(ClientSize.Width / width, ClientSize.Height / height), MaxZoom);
      if (scale <= 0) return;
      g.TranslateTransform((ClientSize.Width - width * scale) / 2, (ClientSize.Height - height * scale) / 2);
      g.ScaleTransform(scale, scale);
      g.TranslateTransform(-left, -top);
    }

    private static void DrawEdges(Graphics g, Dictionary<NodePath, NodeBox> boxes, Step step)
    {
      foreach ((NodePath path, NodeBox child) in boxes)
      {
        if (path.IsRoot) continue;
        NodeBox parent = boxes[path.Parent];
        var start = new PointF(parent.PointerX(path.Last), parent.Bottom);
        var end = new PointF(child.CenterX, child.Y);
        bool active = path.Equals(step.EdgeTo);
        Color color = active ? Theme.Focus : Theme.Edge;
        using var pen = new Pen(color, active ? 4 : 1.6f);
        g.DrawLine(pen, start, end);
        using var dot = new SolidBrush(color);
        g.FillEllipse(dot, start.X - 2.5f, start.Y - 2.5f, 5, 5);
      }
    }

    /// <summary>B+ tree leaves are linked left to right; draw those links as dashed arrows.</summary>
    private static void DrawLeafLinks(Graphics g, StepNode tree, Dictionary<NodePath, NodeBox> boxes,
      NodePath? activeLink)
    {
      List<NodePath> leaves = StepAlgorithms.LeafPaths(tree, NodePath.Root);
      for (int i = 0; i + 1 < leaves.Count; i++)
      {
        NodeBox from = boxes[leaves[i]], to = boxes[leaves[i + 1]];
        bool active = leaves[i + 1].Equals(activeLink);
        float y = from.Y + TreeLayout.CellHeight / 2;
        using var pen = new Pen(active ? Theme.Focus : Theme.LeafLink, active ? 3.5f : 1.5f)
        {
          DashStyle = active ? DashStyle.Solid : DashStyle.Dash,
          CustomEndCap = new AdjustableArrowCap(4, 4),
        };
        g.DrawLine(pen, from.X + from.Width + 4, y, to.X - 5, y);
      }
    }

    private void DrawNode(Graphics g, NodePath path, NodeBox box, Step step)
    {
      var marked = step.Marked.Where(c => c.Path.Equals(path)).Select(c => c.Index).ToHashSet();
      int? compare = path.Equals(step.Focus) ? step.CompareIndex : null;
      using var border = new Pen(Theme.NodeBorder, 1);
      using var textBrush = new SolidBrush(Theme.Text);
      bool signpost = _kind == TreeKind.BPlusTree && !TreePaths.NodeAt(step.Tree!, path).IsLeaf;
      Color plain = signpost ? Theme.Signpost : Theme.NodeFill;
      for (int i = 0; i < box.Keys.Count; i++)
      {
        Color fill = i == compare ? Theme.Compare : marked.Contains(i) ? Theme.Marked : plain;
        var cell = new RectangleF(box.CellX(i), box.Y, TreeLayout.CellWidth, TreeLayout.CellHeight);
        using var fillBrush = new SolidBrush(fill);
        g.FillRectangle(fillBrush, cell);
        g.DrawRectangle(border, cell.X, cell.Y, cell.Width, cell.Height);
        g.DrawString(box.Keys[i].ToString(), _keyFont, textBrush, cell, _centered);
      }
      if (box.Keys.Count == 0)
      {
        var cell = new RectangleF(box.X, box.Y, TreeLayout.CellWidth, TreeLayout.CellHeight);
        using var dashed = new Pen(Theme.NodeBorder, 1) { DashStyle = DashStyle.Dash };
        g.DrawRectangle(dashed, cell.X, cell.Y, cell.Width, cell.Height);
        g.DrawString("∅", _keyFont, textBrush, cell, _centered);
      }

      bool warn = step.Warn.Contains(path);
      if (warn || path.Equals(step.Focus))
      {
        using var outline = new Pen(warn ? Theme.Warn : Theme.Focus, 3);
        g.DrawRectangle(outline, box.X - 3, box.Y - 3, box.Width + 6, TreeLayout.CellHeight + 6);
      }
    }

    private void DrawArrow(Graphics g, NodeBox box, bool warn)
    {
      Color color = warn ? Theme.Warn : Theme.Focus;
      float tipY = box.Y - ArrowGap, cx = box.CenterX, half = ArrowSize / 2;
      using var brush = new SolidBrush(color);
      g.FillPolygon(brush, new[]
      {
        new PointF(cx, tipY),
        new PointF(cx - half, tipY - ArrowSize),
        new PointF(cx + half, tipY - ArrowSize),
      });

      const string label = "working here";
      SizeF size = g.MeasureString(label, _labelFont);
      var rect = new RectangleF(cx - size.Width / 2, tipY - ArrowSize - size.Height - 2,
        size.Width, size.Height);
      using var backdrop = new SolidBrush(Theme.Background);
      g.FillRectangle(backdrop, RectangleF.Inflate(rect, 4, 1));
      g.DrawString(label, _labelFont, brush, rect, _centered);
    }

    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        _keyFont.Dispose();
        _labelFont.Dispose();
        _emptyFont.Dispose();
        _centered.Dispose();
      }
      base.Dispose(disposing);
    }
  }
}
