using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace DevForge
{
    /// <summary>
    /// 給盲人用的地圖格子面板：用方向鍵走格子，
    /// 其他按鍵（W/E/L/T/G/D/Delete、Ctrl+C/Ctrl+V/Shift+V）連同修飾鍵一起交給外層處理。
    /// 畫面另外畫一份彩色格子給低視力者參考。
    /// </summary>
    public sealed class GridPad : Control
    {
        public const int CellSize = 26;
        private const int OriginX = 10;
        private const int OriginY = 10;

        public GridPad()
        {
            SetStyle(
                ControlStyles.Selectable
                | ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);

            TabStop = true;
            BackColor = SystemColors.Window;
            AccessibleRole = AccessibleRole.Pane;
            AccessibleName = "地圖格子";
            AccessibleDescription =
                "方向鍵移動。W 切換牆壁，E 編輯事件，Ctrl C 複製事件，Ctrl V 貼上事件，Shift V 切換貼上模式，L 編輯地點，T 設為起點，G 跳到座標，D 事件雷達，M 背景音樂，F 腳步聲，P 地圖屬性，I 播報地圖資訊，Delete 清除格子。";
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MapDef? Map { get; set; }

        public int MapWidth { get; private set; } = 1;

        public int MapHeight { get; private set; } = 1;

        public int CellX { get; private set; }

        public int CellY { get; private set; }

        public event Action? CellMoved;

        /// <summary>把按鍵連同 Ctrl/Shift/Alt 修飾鍵交給外層，讓 Ctrl+C/Ctrl+V 這類快捷鍵能正確分派。</summary>
        public event Action<KeyEventArgs>? Command;

        public void SetMap(int width, int height, int x, int y)
        {
            MapWidth = Math.Max(1, width);
            MapHeight = Math.Max(1, height);
            CellX = Math.Clamp(x, 0, MapWidth - 1);
            CellY = Math.Clamp(y, 0, MapHeight - 1);
            Invalidate();
        }

        public void MoveTo(int x, int y)
        {
            int oldX = CellX;
            int oldY = CellY;
            CellX = Math.Clamp(x, 0, MapWidth - 1);
            CellY = Math.Clamp(y, 0, MapHeight - 1);
            Invalidate();
            if (oldX != CellX || oldY != CellY)
            {
                CellMoved?.Invoke();
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Delete or Keys.Enter or Keys.Space)
            {
                return true;
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            switch (e.KeyCode)
            {
                case Keys.Left:
                    MoveTo(CellX - 1, CellY);
                    break;
                case Keys.Right:
                    MoveTo(CellX + 1, CellY);
                    break;
                case Keys.Up:
                    MoveTo(CellX, CellY - 1);
                    break;
                case Keys.Down:
                    MoveTo(CellX, CellY + 1);
                    break;
                default:
                    Command?.Invoke(e);
                    break;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            MapDef? map = Map;
            if (map == null)
            {
                return;
            }

            using var wallBrush = new SolidBrush(Color.FromArgb(96, 96, 96));
            using var gridPen = new Pen(Color.Gainsboro);
            using var eventBrush = new SolidBrush(Color.Firebrick);
            using var locationBrush = new SolidBrush(Color.SteelBlue);
            using var startPen = new Pen(Color.SeaGreen, 2f);

            for (int y = 0; y < MapHeight; y++)
            {
                for (int x = 0; x < MapWidth; x++)
                {
                    var rect = new Rectangle(OriginX + x * CellSize, OriginY + y * CellSize, CellSize, CellSize);

                    if (map.IsWall(x, y))
                    {
                        e.Graphics.FillRectangle(wallBrush, rect);
                    }
                    else
                    {
                        e.Graphics.DrawRectangle(gridPen, rect);
                    }

                    if (map.Start.X == x && map.Start.Y == y)
                    {
                        e.Graphics.DrawRectangle(startPen, Rectangle.Inflate(rect, -1, -1));
                    }

                    if (map.LocationAt(x, y) != null)
                    {
                        e.Graphics.FillEllipse(locationBrush, rect.X + 3, rect.Y + 3, 8, 8);
                    }

                    if (map.EventAt(x, y) != null)
                    {
                        e.Graphics.FillEllipse(eventBrush, rect.X + 12, rect.Y + 12, 10, 10);
                    }
                }
            }

            var cursor = new Rectangle(OriginX + CellX * CellSize, OriginY + CellY * CellSize, CellSize, CellSize);
            using var cursorPen = new Pen(Color.OrangeRed, 3f);
            e.Graphics.DrawRectangle(cursorPen, Rectangle.Inflate(cursor, -1, -1));

            if (Focused)
            {
                ControlPaint.DrawFocusRectangle(e.Graphics, cursor);
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }
    }
}
