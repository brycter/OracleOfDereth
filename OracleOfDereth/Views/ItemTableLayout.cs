using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using VirindiViewService;
using VirindiViewService.Controls;

namespace OracleOfDereth
{
    internal static class ItemColumnOptions
    {
        public static event Action Changed;
        public static bool Visible(string context, int column) =>
            SettingsFile.GetSetting(Key(context, column), column == 6 ? "Yes" : "No") == "Yes";

        private static string Key(string context, int column) => context + "ShowItemColumn" + column;

        public static void SetVisible(string context, int column, bool visible)
        {
            SettingsFile.PutSetting(Key(context, column), visible ? "Yes" : "No");
            Changed?.Invoke();
        }

        public static int Width(string context, int column) =>
            int.TryParse(SettingsFile.GetSetting(context + "ItemColumnWidth" + column, ""), out int width) &&
                width >= 64 && width <= 1800 ? width : 0;

        public static void SetWidth(string context, int column, int width)
        {
            SettingsFile.PutSetting(context + "ItemColumnWidth" + column, width.ToString(CultureInfo.InvariantCulture));
            Changed?.Invoke();
        }

        public static void Fit(string context)
        {
            foreach (int column in new[] { 0, 2, 3, 4, 5, 6, 8, 9 })
                SettingsFile.PutSetting(context + "ItemColumnWidth" + column, "");
            Changed?.Invoke();
        }
    }

    internal sealed class ItemTableLayout : IDisposable
    {
        private const int GripWidth = 26;
        private readonly HudView view;
        private readonly HudFixedLayout headers;
        private readonly HudList list;
        private readonly string context;
        private readonly int[] columns;
        private readonly HudStaticText[] labels, grips;
        private readonly Timer timer;
        private readonly Dictionary<string, int> measurements = new Dictionary<string, int>();
        private bool disposed;
        private string fontKey;
        private Font font;
        private int dragColumn = -1, dragStartX, dragStartWidth;

        public ItemTableLayout(HudView view, HudFixedLayout headers, HudList list, string context,
            HudStaticText[] baseLabels, int[] baseColumns)
        {
            this.view = view;
            this.headers = headers;
            this.list = list;
            this.context = context;
            columns = baseColumns.Concat(new[] { 8, 9 }).ToArray();
            labels = baseLabels.Concat(new[]
            {
                new HudStaticText { Text = "Workmanship" }, new HudStaticText { Text = "Spells" }
            }).ToArray();
            grips = new HudStaticText[columns.Length];
            headers.AddControl(labels[labels.Length - 2], new Rectangle(0, 0, 100, 20));
            headers.AddControl(labels[labels.Length - 1], new Rectangle(0, 0, 100, 20));
            for (int i = 0; i < columns.Length; i++)
            {
                grips[i] = new HudStaticText { Text = "<>" };
                grips[i].MouseEvent += Grip_MouseEvent;
                headers.AddControl(grips[i], new Rectangle(0, 0, GripWidth, 20));
            }
            labels[Array.IndexOf(columns, 6)].Text = "Cantrips";
            list.WPadding = 0;
            list.SetColumnWidth(7, 0); // Stable hidden ID index used by the click handlers.
            timer = new Timer { Interval = 25 };
            timer.Tick += ResizeTick;
            ItemColumnOptions.Changed += Refresh;
            Refresh();
        }

        public void Refresh()
        {
            if (disposed || dragColumn >= 0) return;
            string face = view.Theme.GetVal<string>("DefaultTextFontFace");
            int size = view.Theme.GetVal<int>("DefaultTextFontSize");
            bool bold = view.Theme.GetVal<int>("ListTextFontWeight") >= 600;
            string key = face + "|" + size + "|" + bold;
            if (fontKey != key)
            {
                font?.Dispose();
                font = new Font(face, Math.Max(1, size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
                fontKey = key;
                measurements.Clear();
            }
            for (int i = 0; i < columns.Length; i++)
            {
                int column = columns[i];
                bool visible = column < 6 || ItemColumnOptions.Visible(context, column);
                int width = 0;
                if (visible)
                {
                    width = ItemColumnOptions.Width(context, column);
                    if (width == 0)
                    {
                        // Cantrips stay at a compact default until dragged. Other columns fit their text.
                        width = column == 6 ? 300 : Measure(labels[i].Text) + GripWidth * 2;
                        if (column != 6)
                            for (int row = 0; row < list.RowCount; row++)
                                width = Math.Max(width, Measure(((HudStaticText)list[row][column]).Text) + 10);
                    }
                    width = Math.Max(72, Math.Min(width, column == 9 ? 800 : 1800));
                }
                list.SetColumnWidth(column, width);
            }
            LayoutHeaders();
        }

        private int Measure(string text)
        {
            text = text ?? "";
            if (measurements.TryGetValue(text, out int width)) return width;
            if (measurements.Count > 10000) measurements.Clear();
            width = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            measurements[text] = width;
            return width;
        }

        private void LayoutHeaders()
        {
            int left = list.WPaddingOuter;
            for (int column = 0; column < list.ColumnCount; column++)
            {
                int width = list.GetColumnInfo(column).Width;
                int index = Array.IndexOf(columns, column);
                if (index >= 0)
                {
                    bool visible = width > 0;
                    labels[index].Visible = grips[index].Visible = visible;
                    bool centered = column == 4 || column == 5;
                    labels[index].TextAlignment = centered ? WriteTextFormats.Center : (WriteTextFormats)0;
                    int inset = column == 0 ? 19 : centered ? GripWidth : 0;
                    headers.SetControlRect(labels[index], visible
                        ? new Rectangle(left + inset, 0, Math.Max(1, width - inset - GripWidth), 20) : Rectangle.Empty);
                    headers.SetControlRect(grips[index], visible
                        ? new Rectangle(left + width - GripWidth, 0, GripWidth, 20) : Rectangle.Empty);
                }
                left += width;
            }
        }

        private void Grip_MouseEvent(object sender, ControlMouseEventArgs e)
        {
            if (e.EventType != ControlMouseEventArgs.MouseEventType.MouseDown ||
                (Control.MouseButtons & MouseButtons.Left) == 0) return;
            int index = Array.IndexOf(grips, sender as HudStaticText);
            if (index < 0 || !grips[index].Visible) return;
            dragColumn = columns[index];
            dragStartX = Cursor.Position.X;
            dragStartWidth = list.GetColumnInfo(dragColumn).Width;
            timer.Start();
        }

        private void ResizeTick(object sender, EventArgs e)
        {
            int width = Math.Max(72, Math.Min(1800, dragStartWidth + Cursor.Position.X - dragStartX));
            list.SetColumnWidth(dragColumn, width);
            LayoutHeaders();
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                timer.Stop();
                int column = dragColumn;
                dragColumn = -1;
                ItemColumnOptions.SetWidth(context, column, width);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ItemColumnOptions.Changed -= Refresh;
            timer.Stop();
            timer.Tick -= ResizeTick;
            timer.Dispose();
            foreach (var grip in grips) grip.MouseEvent -= Grip_MouseEvent;
            font?.Dispose();
        }
    }
}
