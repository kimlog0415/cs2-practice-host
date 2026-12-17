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
    /// <summary>본 창 즐겨찾기 별·맵 종류·메모와 내보내기·가져오기, 타일 오른쪽 클릭·톱니 메뉴, 고른 타일로 내려 주기.</summary>
    internal sealed partial class MainForm
    {
        // ---------- 즐겨찾기 별 · 맵 종류 딱지 ----------

        /// <summary>사용자가 단 종류가 있으면 진하게, 없으면 이름 앞부분으로 짐작해 흐리게.</summary>
        private void ApplyKind(MapTile tile)
        {
            string chosen = _settings.KindOf(tile.Map.Id);
            if (chosen != null) tile.SetKind(chosen, false);
            else tile.SetKind(MapKind.Guess(tile.Map), true);
        }

        /// <summary>별을 찍으면 그 맵이 칸 맨 앞으로 간다. 보던 칸·고른 맵·스크롤 자리는 그대로.</summary>
        private void ToggleFavorite(string mapId)
        {
            _settings.ToggleFavorite(mapId);
            _settings.Save();
            RefillKeepingView();
        }

        /// <summary>
        /// 목록을 다시 채우되 보던 것은 그대로 둔다 — 보던 칸(기본/창작마당), 고른 맵, 스크롤 자리.
        /// 별을 끄면 고른 맵 쪽으로 화면이 튀었다(다시 채우며 고른 타일로 내려 주는 것이 여기서도 돌아서, 2026-11-29 디렉터).
        /// 다 그릴 때까지 칸을 안 그려 중간 모습이 깜빡이지 않게 한다.
        /// </summary>
        /// <summary>
        /// 목록을 다시 채우며 고른 맵만 지킨다. 「고른 맵을 들고 → 불러오는 중으로 두고 → 채우고 → 되돌리는」 같은 줄이
        /// 다섯 군데 있었다(2026-11-30 코드 점검). 시작할 때도 불리므로 불러오는 중 표시는 원래대로 돌려 둔다.
        /// </summary>
        private void RefillKeepingPick()
        {
            GameMap keep = SelectedMap;
            bool wasLoading = _loading;
            _loading = true;
            try { FillMaps(keep != null ? keep.Id : null); }
            finally { _loading = wasLoading; }
        }

        private void RefillKeepingView()
        {
            bool viewing = _showWorkshop;
            int scroll = -_tileArea.AutoScrollPosition.Y;
            bool wasLoading = _loading;
            _loading = true;
            _holdScroll = true;
            Native.SetRedraw(_tileArea, false);
            try
            {
                RefillKeepingPick();
                // 창작마당 칸을 보다가 새 맵이 생겼으면 그 칸에 머문다 — 고른 맵 쪽으로 튀면 새 맵이 안 보인다
                if (viewing != _showWorkshop) ShowKind(viewing);
                _tileArea.PerformLayout();
                _tileArea.AutoScrollPosition = new Point(0, scroll);
                ScrollTilesBy(0);   // 칸이 줄었으면 끝에 맞춘다
            }
            finally
            {
                _holdScroll = false;
                _loading = wasLoading;
                Native.SetRedraw(_tileArea, true);
                _tileArea.Invalidate(true);
            }
        }

        /// <summary>RefillKeepingView 동안은 고른 타일로 스크롤하지 않는다.</summary>
        private bool _holdScroll;

        private ContextMenuStrip _kindMenu;

        /// <summary>오른쪽 클릭 — 맵 종류를 직접 단다. 지금 단 것에 체크.</summary>
        private void ShowKindMenu(MapTile tile, Point at)
        {
            if (_kindMenu != null) _kindMenu.Dispose();
            _kindMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            _kindMenu.BackColor = Theme.Panel;
            _kindMenu.ForeColor = Theme.Text;
            _kindMenu.Renderer = Theme.MenuRenderer();

            // 그림 크게 보기 — 맨 위. 두 번 눌러도 열리지만 그건 눌러 봐야 안다
            GameMap map = tile.Map;
            var pictures = new ToolStripMenuItem(Strings.PicturesOpen) { ForeColor = Theme.Text };
            pictures.Click += (s, e) => ShowPictures(map);
            _kindMenu.Items.Add(pictures);
            // 창작마당 맵 — 지우기는 Steam 페이지에서(구독 안 한 맵은 「구독」→「구독 취소」). 앱이 폴더를 지우면 Steam 기록과 어긋난다
            if (map.IsWorkshop)
            {
                var page = new ToolStripMenuItem(Strings.WorkshopPageOpen) { ForeColor = Theme.Text, ToolTipText = Strings.WorkshopPageTip };
                _kindMenu.ShowItemToolTips = true;
                page.Click += (s, e) => OpenWorkshopPage(map.WorkshopId);
                _kindMenu.Items.Add(page);
            }
            _kindMenu.Items.Add(new ToolStripSeparator());

            string chosen = _settings.KindOf(tile.Map.Id);
            string id = tile.Map.Id;
            AddKindItem(MapKind.Bomb1, Strings.MarkBomb1, id, chosen);
            AddKindItem(MapKind.Bomb2, Strings.MarkBomb2, id, chosen);
            AddKindItem(MapKind.Hostage, Strings.MarkHostage, id, chosen);
            AddKindItem(MapKind.Other, Strings.MarkOther, id, chosen);
            _kindMenu.Items.Add(new ToolStripSeparator());
            var clear = new ToolStripMenuItem(Strings.MarkClear) { Enabled = chosen != null, ForeColor = chosen != null ? Theme.Text : Theme.Dim };
            clear.Click += (s, e) => SetMapKind(id, null);
            _kindMenu.Items.Add(clear);

            // 메모 — 종류와 따로 단다
            _kindMenu.Items.Add(new ToolStripSeparator());
            string note = _settings.NoteOf(id);
            string label = tile.Map.TileName;
            var write = new ToolStripMenuItem(note == null ? Strings.NoteAdd : Strings.NoteEdit) { ForeColor = Theme.Text };
            write.Click += (s, e) => EditNote(id, label);
            _kindMenu.Items.Add(write);
            if (note != null)
            {
                var drop = new ToolStripMenuItem(Strings.NoteClear) { ForeColor = Theme.Text };
                drop.Click += (s, e) => SetMapNote(id, null);
                _kindMenu.Items.Add(drop);
            }

            _kindMenu.Show(tile, at);
        }

        /// <summary>Steam 앱 안에서 연다 — 거기는 로그인돼 있어 구독 취소 버튼이 바로 듣는다. Steam이 안 열리면 웹 페이지로.</summary>
        private void OpenWorkshopPage(string workshopId)
        {
            try { using (Process.Start(WorkshopPageInSteam(workshopId))) { } }
            catch (Exception) { OpenInBrowser(WorkshopPageOnWeb(workshopId)); }
        }

        internal static string WorkshopPageInSteam(string workshopId)
        {
            return "steam://url/CommunityFilePage/" + workshopId;
        }

        internal static string WorkshopPageOnWeb(string workshopId)
        {
            return "https://steamcommunity.com/sharedfiles/filedetails/?id=" + workshopId;
        }

        /// <summary>맵 그림 보기 창. 닫을 때까지 이 창은 기다린다 — 보고 나서 고르는 흐름이다.</summary>
        private void ShowPictures(GameMap map)
        {
            using (var viewer = new MapViewer(map, map.TileName)) viewer.ShowDialog(this);
        }

        /// <summary>톱니 메뉴 — 별·종류·메모를 다른 PC로 옮기기. 맵 하나가 아니라 전부라 타일 메뉴에서 뺐다.</summary>
        private void ShowSettingsMenu()
        {
            if (_settingsMenu != null) _settingsMenu.Dispose();
            _settingsMenu = new ContextMenuStrip { ShowImageMargin = false };
            _settingsMenu.BackColor = Theme.Panel;
            _settingsMenu.ForeColor = Theme.Text;
            _settingsMenu.Renderer = Theme.MenuRenderer();

            var export = new ToolStripMenuItem(Strings.MarksExport) { ForeColor = Theme.Text };
            export.Click += (s, e) => ExportMarks();
            _settingsMenu.Items.Add(export);
            var import = new ToolStripMenuItem(Strings.MarksImport) { ForeColor = Theme.Text };
            import.Click += (s, e) => ImportMarks();
            _settingsMenu.Items.Add(import);

            // 버튼 아래, 오른쪽 끝을 버튼에 맞춘다 — 창 오른쪽 끝이라 왼쪽으로 펼친다
            _settingsMenu.Show(_settingsButton, new Point(_settingsButton.Width, _settingsButton.Height), ToolStripDropDownDirection.BelowLeft);
        }

        /// <summary>톱니 — 글꼴마다 ⚙ 모양이 달라(맑은 고딕엔 없다) 직접 그린다. 이빨 여덟 개와 가운데 구멍.</summary>
        private static void DrawGear(Graphics g, Rectangle box)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = box.Width / 2f, cy = box.Height / 2f;
            const int Teeth = 8;
            const float Outer = 9.5f, Inner = 7f, Hole = 3f;
            var points = new PointF[Teeth * 4];
            for (int i = 0; i < Teeth; i++)
            {
                double a = i * 2 * Math.PI / Teeth;
                double w = Math.PI / Teeth * 0.45;   // 이빨 반 폭(각도)
                points[i * 4 + 0] = new PointF(cx + (float)(Math.Cos(a - w * 1.5) * Inner), cy + (float)(Math.Sin(a - w * 1.5) * Inner));
                points[i * 4 + 1] = new PointF(cx + (float)(Math.Cos(a - w) * Outer), cy + (float)(Math.Sin(a - w) * Outer));
                points[i * 4 + 2] = new PointF(cx + (float)(Math.Cos(a + w) * Outer), cy + (float)(Math.Sin(a + w) * Outer));
                points[i * 4 + 3] = new PointF(cx + (float)(Math.Cos(a + w * 1.5) * Inner), cy + (float)(Math.Sin(a + w * 1.5) * Inner));
            }
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(points);
                path.AddEllipse(cx - Hole, cy - Hole, Hole * 2, Hole * 2);   // 짝홀 채우기라 구멍이 뚫린다
                using (var ink = new SolidBrush(Theme.Text)) g.FillPath(ink, path);
            }
        }

        private void AddKindItem(string kind, string text, string mapId, string chosen)
        {
            var item = new ToolStripMenuItem(text) { Checked = kind == chosen, ForeColor = Theme.Text };
            item.Click += (s, e) => SetMapKind(mapId, kind);
            _kindMenu.Items.Add(item);
        }

        /// <summary>kind가 null이면 표시를 지운다(다시 짐작으로 돌아간다).</summary>
        private void SetMapKind(string mapId, string kind)
        {
            _settings.SetKind(mapId, kind);
            _settings.Save();
            foreach (MapTile tile in Tiles.Where(t => t.Map.Id == mapId)) ApplyKind(tile);
            // 종류로 거르는 중이면 그 맵이 남을지가 바뀐다 — 「종류 없음」에서 종류를 달면 거기서 빠져야 한다
            if (Filtering) RefillKeepingView();
        }

        private void ExportMarks()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = Strings.MarksFilter;
                dialog.FileName = "cs2-practice-host-marks.json";
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { _settings.ExportMarks(dialog.FileName); }
                catch (Exception) { Tell(Strings.MarksCannotSave); return; }
                Tell(Strings.MarksExported(dialog.FileName));
            }
        }

        /// <summary>합친 뒤 별 순서가 바뀔 수 있어서 타일을 다시 채운다(보던 칸·고른 맵은 그대로).</summary>
        private void ImportMarks()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = Strings.MarksFilter;
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                // 읽다 실패하면 반쯤 합친 상태가 남지 않게, 지금 설정을 다시 읽은 사본에 합쳐 본다
                Settings trial = Settings.Load();
                int maps;
                try { maps = trial.ImportMarks(dialog.FileName); }
                catch (Exception) { Tell(Strings.MarksBadFile); return; }

                _settings.ImportMarks(dialog.FileName);
                _settings.Save();
                RefillKeepingView();
                Tell(Strings.MarksImported(maps));
            }
        }

        /// <summary>메모를 타일에 싣고, 마우스를 올리면 전체가 보이게 한다.</summary>
        private void ApplyNote(MapTile tile)
        {
            tile.Note = _settings.NoteOf(tile.Map.Id);
            _tips.SetToolTip(tile, tile.Note);
        }

        private void SetMapNote(string mapId, string note)
        {
            _settings.SetNote(mapId, note);
            _settings.Save();
            foreach (MapTile tile in Tiles.Where(t => t.Map.Id == mapId)) ApplyNote(tile);
            if (Filtering) RefillKeepingView();   // 메모로 찾는 중이면 맞는지가 바뀐다
        }

        /// <summary>한 줄 메모 창. 비우고 저장하면 지운 것으로 본다.</summary>
        private void EditNote(string mapId, string mapLabel)
        {
            using (var dialog = new Form())
            {
                dialog.Text = Strings.NoteTitle(mapLabel);
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.BackColor = Theme.Panel;
                dialog.ForeColor = Theme.Text;
                dialog.Font = Theme.UiFont(10);
                dialog.ClientSize = new Size(420, 150);

                var hint = new Label { Text = Strings.NoteHint, ForeColor = Theme.SubText, AutoSize = false,
                                       Location = new Point(14, 10), Size = new Size(392, 40) };   // 영어는 한 줄에 안 들어갔다(처음 보는 눈)
                var box = new TextBox { Text = _settings.NoteOf(mapId) ?? "", MaxLength = Settings.NoteMaxLength,
                                        Location = new Point(14, 56), Size = new Size(392, 26),
                                        BackColor = Theme.Well, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
                var save = new Button { Text = Strings.NoteSave, DialogResult = DialogResult.OK,
                                        Location = new Point(222, 102), Size = new Size(88, 32) };
                var cancel = new Button { Text = Strings.NoteCancel, DialogResult = DialogResult.Cancel,
                                          Location = new Point(318, 102), Size = new Size(88, 32) };
                Theme.FlatGold(save);
                Theme.FlatPlain(cancel);
                dialog.Controls.AddRange(new Control[] { hint, box, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.Shown += (s, e) => { box.Focus(); box.SelectAll(); };

                if (dialog.ShowDialog(this) == DialogResult.OK) SetMapNote(mapId, box.Text);
            }
        }

        private IEnumerable<MapTile> Tiles
        {
            get { return _tileArea.Controls.OfType<MapTile>(); }
        }

        private void SyncTileSelection()
        {
            GameMap selected = SelectedMap;
            foreach (MapTile tile in Tiles)
            {
                tile.Selected = selected != null && tile.Map.Id == selected.Id;
                if (tile.Selected && !_holdScroll) ScrollTo(tile);
            }
        }

        /// <summary>
        /// 고른 타일이 칸 밖이면 보이게 내린다. 창이 뜨기 전엔 먹지 않아서 Shown 뒤에 한 번 더 부른다.
        /// </summary>
        private void ScrollTo(MapTile tile)
        {
            if (!_tileArea.IsHandleCreated) return;
            _tileArea.PerformLayout();   // 막 다시 채운 직후면 타일이 아직 제자리가 아니라 위치를 잘못 잰다
            _tileArea.ScrollControlIntoView(tile);
            UpdateThumb();
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            // 목록을 비우는 동안에도 불린다. 그때는 고른 모드가 없어 읽을 것이 없다
            if (_mode.SelectedIndex < 0) return;

            RefillKeepingPick();
            SaveAll();
        }
    }
}
