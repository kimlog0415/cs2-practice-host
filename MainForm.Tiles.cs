using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>본 창 탭과 타일 — 모드 탭, 내장·창작마당 타일 채우기·고르기·찾기.</summary>
    internal sealed partial class MainForm
    {
        // ---------- 탭과 타일 ----------

        /// <summary>모드 탭. 게임 '연습' 탭의 순서 그대로다. 언어를 바꾸면 이름이 바뀌니 다시 만든다.</summary>
        private void BuildTabs()
        {
            _tabs.Controls.Clear();
            int count = GameData.Modes.Length;
            int width = (_tabs.Width - (count - 1) * 4) / count;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var tab = new RadioButton
                {
                    Text = GameData.Modes[i].Name,
                    Appearance = Appearance.Button,
                    AutoCheck = false,              // 고른 것은 _mode가 정한다. 눌렀다고 먼저 바뀌면 둘이 어긋난다
                    TextAlign = ContentAlignment.MiddleCenter,
                    Location = new Point(i * (width + 4), 0),
                    Size = new Size(width, _tabs.Height),
                    TabStop = false,
                };
                // CS2 메뉴 탭처럼 상자 없이 글자와 밑줄만. 고른 탭은 금색 글자 + 금색 밑줄
                Theme.Flat(tab, Theme.TabBack, Theme.TabBack, Theme.SubText);
                tab.FlatAppearance.BorderSize = 0;
                tab.FlatAppearance.CheckedBackColor = tab.BackColor;
                tab.Paint += (s, e) =>
                {
                    var t = (RadioButton)s;
                    if (!t.Checked) return;
                    using (var under = new SolidBrush(Theme.Gold))
                        e.Graphics.FillRectangle(under, 6, t.Height - 3, t.Width - 12, 3);
                };
                tab.Click += (s, e) => OnTabClick(index);
                _tips.SetToolTip(tab, Strings.ModeTip(GameData.Modes[i].Key));
                _tabs.Controls.Add(tab);
            }
            SyncTabs();
        }

        private void OnTabClick(int index)
        {
            if (index == _mode.SelectedIndex) { RescanMaps(this, EventArgs.Empty); return; }
            _mode.SelectedIndex = index;   // OnModeChanged가 맵 타일을 다시 채운다
        }

        private void SyncTabs()
        {
            for (int i = 0; i < _tabs.Controls.Count; i++)
            {
                var tab = (RadioButton)_tabs.Controls[i];
                tab.Checked = i == _mode.SelectedIndex;
                tab.ForeColor = tab.Checked ? Theme.Gold : Theme.SubText;
                tab.Font = Theme.UiFont(10.5f, tab.Checked ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        /// <summary>
        /// 빈 칸에 흐린 안내 글(EM_SETCUEBANNER). 비어 있는 「찾기」 칸은 무엇을 치는 곳인지 안 보였다(2026-11-29 처음 보는 눈).
        /// 핸들이 아직 없으면 생길 때 단다.
        /// </summary>
        private static void SetCue(TextBox box, string cue)
        {
            if (box.IsHandleCreated) Native.SetCue(box, cue);
            else box.HandleCreated += (s, e) => Native.SetCue(box, cue);
        }

        /// <summary>
        /// 찾기 칸 — 한 글자마다 타일을 전부 다시 만들었다(2026-11-30 코드 점검). 치는 동안 잠깐 기다렸다 한 번 거른다.
        /// 창이 안 떠 있으면(확인기) 바로 거른다.
        /// </summary>
        private readonly Timer _searchDelay = new Timer { Interval = 150 };

        private void OnSearchTyped()
        {
            _searchDelay.Stop();
            if (!Visible) { ApplyFilter(); return; }
            _searchDelay.Start();
        }

        /// <summary>언어를 바꿀 때 종류 칸을 다시 채우는 동안은 거르기를 다시 돌리지 않는다.</summary>
        private bool _filling;

        private void ApplyFilter()
        {
            if (_filling || _loading) return;
            RenderTiles();
            GameMap selected = SelectedMap;
            foreach (MapTile tile in Tiles) tile.Selected = selected != null && tile.Map.Id == selected.Id;
        }

        private bool Filtering
        {
            get { return _search.Text.Trim().Length > 0 || _kindFilter.SelectedIndex > 0; }
        }

        /// <summary>
        /// 찾기 — 이름(한·영)·맵 파일 이름·메모에서 대소문자 없이. 종류 — 단 표시가 먼저, 없으면 이름 앞부분 짐작.
        /// 짐작한 폭탄 맵(`de_`)은 지점 수를 모르지만 거의 2곳이라 「2곳」에 넣는다. 「종류 없음」은 직접 단 종류가 없는 맵
        /// (짐작 딱지만 있는 맵 포함) — 그게 생기며 「기타」는 기타로 단 맵만 남겼다(2026-11-29 디렉터).
        /// </summary>
        private bool PassesFilter(GameMap map)
        {
            string query = _search.Text.Trim();
            if (query.Length > 0)
            {
                string hay = string.Join(" ", map.TileName, map.Ko, map.En, map.Id, map.WorkshopMapName, _settings.NoteOf(map.Id));
                if (hay.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }

            int pick = _kindFilter.SelectedIndex;
            if (pick <= 0) return true;
            string want = KindFilterValues[pick];
            string chosen = _settings.KindOf(map.Id);
            if (want == KindUnset) return chosen == null;
            string kind = chosen ?? MapKind.Guess(map);
            if (kind == MapKind.Bomb) kind = MapKind.Bomb2;
            return kind == want;
        }

        /// <summary>_maps 중 왼쪽 탭이 가리키는 쪽만 타일로.</summary>
        private void RenderTiles()
        {
            _tileArea.SuspendLayout();
            // 말풍선(_tips)은 단 컨트롤을 붙잡고 있어서, 떼지 않고 버리면 다시 그릴 때마다 옛 타일이 쌓였다
            foreach (Control old in _tileArea.Controls.Cast<Control>().ToArray()) { _tips.SetToolTip(old, null); old.Dispose(); }
            _tileArea.Controls.Clear();

            for (int i = 0; i < _maps.Length; i++)
            {
                if (_maps[i].IsWorkshop != _showWorkshop) continue;
                if (!PassesFilter(_maps[i])) continue;
                int index = i;
                var tile = new MapTile(_maps[i]) { Favorite = _settings.IsFavorite(_maps[i].Id) };
                ApplyKind(tile);
                ApplyNote(tile);
                tile.Click += (s, e) => _map.SelectedIndex = index;
                tile.StarClicked += (s, e) => ToggleFavorite(((MapTile)s).Map.Id);
                tile.PicturesRequested += (s, e) => ShowPictures(((MapTile)s).Map);
                tile.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right && !((MapTile)s).IsDisposed) ShowKindMenu((MapTile)s, e.Location); };
                if (!_tileSize.IsEmpty) tile.Size = _tileSize;
                _tileArea.Controls.Add(tile);
            }

            // 스크롤 범위가 마지막 줄 타일의 아래 여백·칸 안쪽 여백을 안 쳐서, 끝까지 내려도 맨 아랫줄 이름이
            // 잘렸다(B 실기). 마지막 타일 뒤에서 줄을 끊고 빈 칸 하나를 둬 그만큼 더 내려가게 한다
            if (!Tiles.Any() && Filtering)
                _tileArea.Controls.Add(new Label
                {
                    Text = Strings.FilterNoMatch, AutoSize = true, ForeColor = Theme.SubText,
                    BackColor = Color.Transparent, Margin = new Padding(10, 12, 0, 0),
                });

            MapTile last = _tileArea.Controls.OfType<MapTile>().LastOrDefault();
            if (last != null)
            {
                _tileArea.SetFlowBreak(last, true);
                _tileArea.Controls.Add(new Control { Size = new Size(1, _tileArea.Padding.Bottom + 2), Margin = new Padding(0) });
            }

            _tileArea.AutoScrollPosition = new Point(0, 0);
            _tileArea.ResumeLayout();
            SyncKindTabs();
        }

        /// <summary>왼쪽 탭 — 지금 보이는 쪽을 켜고, 맵 수를 붙인다. 창작마당 맵이 없는 모드면 그 탭은 흐리게.</summary>
        private void SyncKindTabs()
        {
            int workshop = _maps.Count(m => m.IsWorkshop);
            _kindBuiltIn.Text = Strings.KindBuiltIn + "\n" + (_maps.Length - workshop);
            _kindWorkshop.Text = Strings.KindWorkshop + "\n" + workshop;
            _kindWorkshop.Enabled = workshop > 0;
            _sortLabel.Visible = _sort.Visible = _showWorkshop;   // 기본 맵은 사이트 목록 순서라 정렬이 없다

            foreach (RadioButton kind in new[] { _kindBuiltIn, _kindWorkshop })
            {
                kind.Checked = (kind == _kindWorkshop) == _showWorkshop;
                kind.BackColor = kind.Checked ? Theme.BlueFill : Theme.Panel;
                kind.FlatAppearance.CheckedBackColor = Theme.BlueFill;
                kind.FlatAppearance.BorderColor = kind.Checked ? Theme.Blue : Theme.Edge;
                kind.ForeColor = kind.Checked ? Theme.Text : Theme.SubText;
                kind.Font = Theme.UiFont(10, kind.Checked ? FontStyle.Bold : FontStyle.Regular);
            }
        }
    }
}
