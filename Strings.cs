using System.Globalization;

namespace CS2PracticeHost
{
    /// <summary>
    /// 화면에 나가는 문구를 한곳에 모은다. 주석·로그·cfg 표시는 우리 것이라 번역하지 않는다.
    /// </summary>
    internal static class Strings
    {
        public static bool En;

        /// <summary>설정에 저장된 값이 없으면 윈도우 표시 언어를 따른다 (한국어가 아니면 영어).</summary>
        public static void Init(string saved)
        {
            if (saved == "ko") { En = false; return; }
            if (saved == "en") { En = true; return; }
            En = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ko";
        }

        public static string Code { get { return En ? "en" : "ko"; } }

        private static string T(string ko, string en) { return En ? en : ko; }

        // ---------- 글꼴 ----------

        /// <summary>맑은 고딕은 한글용이라 영문에서는 자막처럼 떠 보인다.</summary>
        public static string UiFont { get { return T("맑은 고딕", "Segoe UI"); } }

        // ---------- 머리 ----------

        public static string LangToggle { get { return T("EN", "한"); } }
        public static string LangToggleTip { get { return T("English", "한국어"); } }
        public static string HelpTip { get { return T("사용법 보기", "Open the guide"); } }
        public static string SettingsTip { get { return T("설정 — 별·종류·메모 내보내기·가져오기", "Settings — export or import stars, types and notes"); } }

        // ---------- 줄 이름 ----------

        public static string KindBuiltIn { get { return T("기본 맵", "Built-in"); } }
        public static string KindWorkshop { get { return T("창작마당", "Workshop"); } }

        // 타일 오른쪽 클릭 — 맵 종류는 사람이 단다
        public static string MarkBomb1 { get { return T("폭탄 · 지점 1곳", "Bomb · 1 site"); } }
        public static string MarkBomb2 { get { return T("폭탄 · 지점 2곳", "Bomb · 2 sites"); } }
        public static string MarkHostage { get { return T("인질", "Hostage"); } }
        public static string MarkOther { get { return T("기타", "Other"); } }
        // 「표시」는 별·메모와 섞여 무엇을 지우는지 몰랐다 — 종류로 부른다(2026-11-29 처음 보는 눈)
        public static string MarkClear { get { return T("종류 지우기", "Clear type"); } }

        // 타일 오른쪽 클릭 — 메모(2026-11-28 디렉터, 썸네일만으로는 찾기 힘들다)
        public static string NoteAdd { get { return T("메모 달기…", "Add note…"); } }
        public static string NoteEdit { get { return T("메모 고치기…", "Edit note…"); } }
        public static string NoteClear { get { return T("메모 지우기", "Remove note"); } }
        public static string NoteTitle(string map) { return T("메모 — ", "Note — ") + map; }
        public static string NoteHint { get { return T("타일에 보일 한 줄 메모 (예: 에임 연습, 친구랑 3대3)", "A one-line note shown on the tile (e.g. aim practice, 3v3 with friends)"); } }
        public static string NoteSave { get { return T("저장", "Save"); } }
        public static string NoteCancel { get { return T("취소", "Cancel"); } }

        // 맵 그림 보기 — 타일 그림 한 장으로는 「지난번 그 맵」을 못 알아봤다(2026-11-30 디렉터)
        public static string PicturesOpen { get { return T("그림 크게 보기", "View pictures"); } }

        // 창작마당 맵 지우기는 Steam 구독 취소로만 한다 — 폴더를 손으로 지우면 Steam 기록이 남아 그 맵 방에 못 들어온다(2026-12-17 디렉터)
        public static string WorkshopPageOpen { get { return T("Steam 창작마당 페이지 열기", "Open Steam Workshop page"); } }
        // 남의 방에 들어가며 받은 맵은 구독이 아니라 페이지에 「구독」만 있다 — 구독했다 바로 취소하면 Steam이 지운다(2026-12-17 app-review 시험)
        public static string WorkshopPageTip { get { return T("이 맵을 지우려면 열린 페이지에서 「구독」을 누른 뒤 「구독 취소」를 누르세요.\n이미 구독한 맵은 「구독 취소」만 누르면 됩니다.", "To remove this map, click Subscribe on the page, then Unsubscribe.\nIf you already subscribed, just click Unsubscribe."); } }
        public static string PicturesTitle(string map) { return T("그림 — ", "Pictures — ") + map; }
        public static string PicturesLoading { get { return T("불러오는 중…", "Loading…"); } }
        public static string PicturesNone { get { return T("이 맵은 볼 그림이 없어요", "No pictures for this map"); } }
        public static string PictureFailed { get { return T("이 그림을 못 읽었어요", "Couldn't read this picture"); } }
        public static string PicturesHint { get { return T("← → 로 넘기기 · Esc 닫기", "← → to flip · Esc to close"); } }
        public static string PictureShot(int n) { return T("그림 ", "Picture ") + n; }
        public static string PictureRadar { get { return T("미니맵", "Minimap"); } }
        public static string PictureRadarUpper { get { return T("미니맵 위층", "Minimap upper"); } }
        public static string PictureRadarLower { get { return T("미니맵 아래층", "Minimap lower"); } }
        public static string PictureFloorUpper { get { return T("위층", "Upper"); } }
        public static string PictureFloorLower { get { return T("아래층", "Lower"); } }

        // 맵 찾기 — 검색과 종류 거르기(2026-11-28 디렉터)
        public static string FilterSearch { get { return T("찾기", "Search"); } }
        public static string FilterSearchTip { get { return T("맵 이름이나 메모로 찾아요", "Find by map name or note"); } }
        public static string FilterSearchCue { get { return T("이름·메모", "Name, note"); } }
        public static string FilterKind { get { return T("종류", "Type"); } }
        public static string FilterAll { get { return T("전체", "All"); } }
        public static string FilterBomb1 { get { return T("폭탄 1곳", "Bomb · 1"); } }
        public static string FilterBomb2 { get { return T("폭탄 2곳", "Bomb · 2"); } }
        public static string FilterOther { get { return T("기타", "Other"); } }
        public static string FilterUnset { get { return T("종류 없음", "No type"); } }
        public static string FilterKindTip { get { return T("「폭탄 2곳」에는 흐린 폭탄 딱지(de_로 짐작한 맵)도 들어가요. 「종류 없음」은 종류를 직접 안 단 맵만 보여요", "\"Bomb · 2\" also includes maps guessed from de_ (faint bomb mark). \"No type\" shows only maps you have not given a type"); } }
        public static string FilterNoMatch { get { return T("맞는 맵이 없어요", "No maps match"); } }

        // 창작마당 칸 정렬(2026-12-12 디렉터)
        public static string SortLabel { get { return T("정렬", "Sort"); } }
        public static string SortName { get { return T("이름순", "Name"); } }
        public static string SortNewest { get { return T("최신순", "Newest"); } }
        public static string SortOldest { get { return T("오래된순", "Oldest"); } }
        public static string SortTip { get { return T("최신순은 이 PC에 받은 때를 따라요. 별 찍은 맵은 늘 맨 앞이에요", "Newest follows when the map was downloaded to this PC. Starred maps always come first"); } }

        // 별·종류·메모를 다른 PC로 옮기기(2026-11-28 디렉터)
        public static string MarksExport { get { return T("별·종류·메모 내보내기…", "Export stars, types and notes…"); } }
        public static string MarksImport { get { return T("별·종류·메모 가져오기…", "Import stars, types and notes…"); } }
        public static string MarksFilter { get { return T("CS2 Practice Host 별·종류·메모 (*.json)|*.json", "CS2 Practice Host stars, types and notes (*.json)|*.json"); } }
        public static string MarksExported(string path) { return T("내보냈어요.\n" + path + "\n\n다른 PC의 앱에서 「가져오기」로 이 파일을 고르면 돼요.", "Exported.\n" + path + "\n\nOn the other PC, choose this file with \"Import\"."); }
        public static string MarksImported(int maps) { return T("맵 " + maps + "개의 별·종류·메모를 가져왔어요. 이 PC에만 있던 것은 그대로예요.", "Imported stars, types and notes for " + maps + " maps. Anything only on this PC is kept."); }
        public static string MarksBadFile { get { return T("이 앱에서 내보낸 파일이 아니에요. 아무것도 바꾸지 않았어요.", "That is not a file exported from this app. Nothing was changed."); } }
        public static string MarksCannotSave { get { return T("파일을 저장하지 못했어요. 다른 폴더를 골라 주세요.", "Could not save the file. Please pick another folder."); } }

        /// <summary>모드 탭에 마우스를 올리면 뜨는 설명(디렉터 요청). 숫자는 틀리기 쉬워 넣지 않는다.</summary>
        public static string ModeTip(string modeKey)
        {
            switch (modeKey)
            {
                case "casual": return T("가볍게 하는 폭탄·인질전. 팀원 피해가 없고 장비를 넉넉히 준다",
                                        "Relaxed bomb/hostage matches. No team damage, generous equipment");
                case "competitive": return T("5대5 정식 규칙. 돈 관리·팀원 피해가 있다",
                                             "5v5 with full rules — economy and team damage");
                case "wingman": return T("2대2, 작은 맵에서 폭탄 지점 하나로 짧게",
                                         "2v2 on a small map with one bombsite");
                case "rush": return T("3대3 짧은 경기. 빈자리는 봇이 채운다",
                                      "Short 3v3 matches; bots fill empty slots");
                case "deathmatch": return T("죽어도 바로 다시 살아난다. 킬 점수로 겨룬다",
                                            "Respawn instantly; compete on kills");
                case "armsrace": return T("킬할 때마다 다음 무기로 바뀐다. 마지막 무기로 먼저 킬하면 이긴다",
                                          "Each kill moves you to the next weapon; first kill with the last one wins");
                case "retake": return T("폭탄이 이미 설치된 자리에서 대테러가 되찾는다. 테러리스트는 봇이 지킨다",
                                        "CTs retake a site where the bomb is already planted; bots defend as T");
                default: return null;
            }
        }
        public static string RowBots { get { return T("봇 수", "Bots"); } }
        public static string RowLevel { get { return T("봇 난이도", "Difficulty"); } }
        public static string RowTeam { get { return T("봇 팀", "Bot team"); } }
        public static string RowCheats { get { return T("치트", "Cheats"); } }
        public static string CheatsOff { get { return T("끔", "Off"); } }
        public static string CheatsOn { get { return T("켬 (친구도 F8)", "On (friends get F8 too)"); } }

        /// <summary>
        /// 치트를 켰을 때 — 친구 쪽 F8은 친구가 한 번 걸어야 한다. 앱이 친구 PC에 키를 걸 수 없고,
        /// 참가 링크에 bind를 섞으면 CS2가 링크 명령을 통째로 버린다(+connect 하나일 때만 받는다, 2026-12-22 시험).
        /// 친구는 개발자 콘솔이 꺼져 있는 일이 많아 콘솔 켜는 법부터 적는다(2026-12-21 실게임).
        /// </summary>
        public static string CheatsNote
        {
            get
            {
                return T("\n※ 치트 켬 — 친구는 설정 → 게임 → 개발자 콘솔 사용을 「예」로 두고 콘솔(~)에 bind F8 kill 을 한 번 치면 F8로 빠져나와요",
                         "\n* Cheats on — friends set Settings → Game → Enable Developer Console to Yes, type bind F8 kill in the console (~) once, then F8 gets them unstuck");
            }
        }

        // ---------- 고르는 값 ----------

        public static string BotCountDefault { get { return T("게임 기본값", "Game default"); } }

        /// <summary>
        /// 받아 둔 창작마당 맵. 기본 맵과 섞이지 않게 앞에 표시를 붙인다.
        /// 제작자가 붙인 제목은 꽤 길 때가 있어(괄호 설명·이모지까지) 칸을 넘치지 않게 자른다.
        /// </summary>
        public static string WorkshopMap(string shown)
        {
            const int Limit = 34;
            if (shown != null && shown.Length > Limit) shown = shown.Substring(0, Limit).TrimEnd() + "…";
            return T("창작마당 · " + shown, "Workshop · " + shown);
        }

        public static string BotCount(int n)
        {
            if (!En) return n + " 명";
            return n == 1 ? "1 bot" : n + " bots";
        }

        // ---------- 버튼 ----------

        public static string Launch { get { return T("▶  CS2 켜고 서버 열기", "▶  Launch CS2 and open server"); } }
        public static string Relaunch { get { return T("▶  CS2 다시 켜고 서버 열기", "▶  Relaunch CS2 and open server"); } }
        public static string CopyLink { get { return T("참가 링크 복사\n(친구에게 보내기)", "Copy join link\n(send to a friend)"); } }
        public static string CopyAddress { get { return T("콘솔용 주소 복사", "Copy console address"); } }

        // ---------- 새 판 알림 (덮는 판) ----------
        // 띠 아래 한 줄로 두니 놓치고 지나갔다(2026-10-04 디렉터 지적). 창을 덮는다.

        public static string UpdateTitle { get { return T("새 판이 나왔어요", "A new version is out"); } }

        /// <summary>쓰는 판과 새 판을 나란히. 번호뿐이라 언어를 안 가린다.</summary>
        public static string UpdateVersions(string mine, string newer)
        {
            return mine + "   →   " + newer;
        }

        /// <summary>
        /// 설치기가 없는 단일 exe라 앱이 스스로 갈아치울 수 없다(돌고 있는 자기 파일이 잠긴다).
        /// 받아서 덮는 것은 사람이 하는 일이므로 그걸 문구로 말해 준다.
        /// 켜 둔 채로는 덮어쓸 수 없어서 「받으러 가기」를 누르면 앱이 닫힌다 — 그것도 미리 말한다(2026-11-25).
        /// </summary>
        public static string UpdateHow
        {
            get
            {
                return T("받으러 가면 이 앱은 닫혀요.\n받은 파일로 덮은 뒤 다시 열어 주세요.",
                         "This app closes when you go to get it.\nReplace the file, then open it again.");
            }
        }

        public static string UpdateGet { get { return T("받으러 가기", "Get it"); } }
        public static string UpdateLater { get { return T("나중에", "Later"); } }

        // ---------- 상태 띠 ----------

        public static string BannerOff { get { return T("○  CS2 꺼져 있음 · 아래 ▶ 버튼으로 시작", "○  CS2 not running · press ▶ below"); } }
        public static string BannerNoLog { get { return T("●  CS2 실행 중 · 주소를 읽으려면 ▶로 다시 켜기", "●  CS2 running · relaunch with ▶ to read address"); } }
        public static string BannerNoServer { get { return T("●  CS2 실행 중 · 서버 없음 (메인 화면)", "●  CS2 running · no server (main menu)"); } }

        public static string BannerServerOpen(string time)
        {
            return T("●  서버 열림 (" + time + ") · 맵 안에서 F10",
                     "●  Server open (" + time + ") · F10 in game");
        }

        // ---------- 가운데 안내 ----------

        /// <summary>head가 있으면 「저장됐어요!」 자리에 그 글을 쓴다(맵 목록이 바뀌었다는 알림 등). 줄 수는 그대로다 — 칸이 꽉 찼다.</summary>
        public static string Saved(string mode, string map, string note, string head = null)
        {
            return T(
                (head ?? "저장됐어요!") + "  (" + mode + " / " + map + ")" + note + "\n\n" +
                "▶ 버튼 : CS2 켜고 서버 열기 (항상 이걸로 켜세요)\n" +
                "F10 : (맵 안에서) 맵·모드 바꾸기 — 친구들 그대로\n" +
                "F8 : 어딘가 끼었을 때 내 캐릭터 죽이기 (다시 나와요)\n" +
                "※ 봇 설정은 맵을 새로 열 때 반영돼요\n" +
                "※ 방장이 메뉴로 나가면 서버가 닫혀요",

                (head ?? "Saved!") + "  (" + mode + " / " + map + ")" + note + "\n\n" +
                "▶ button : launch CS2 and open the server (always use this)\n" +
                "F10 : change map/mode while in a map — friends stay in\n" +
                "F8 : stuck somewhere? kill yourself to respawn\n" +
                "* Bot settings apply when a map loads\n" +
                "* The server closes if the host returns to the menu");
        }

        /// <summary>
        /// 창을 다시 앞으로 가져왔을 때 맵 목록이 실제로 바뀌어 타일을 다시 그렸다는 한 줄.
        /// 말없이 깜빡이면 고장으로 보인다(2026-11-29 디렉터).
        /// </summary>
        public static string MapsChanged(int added, int removed)
        {
            string ko = added > 0 && removed > 0 ? "새 맵 " + added + "개 · 빠진 맵 " + removed + "개"
                      : added > 0 ? "새 맵 " + added + "개" : "빠진 맵 " + removed + "개";
            string en = added > 0 && removed > 0 ? added + " new · " + removed + " removed"
                      : added > 0 ? added + " new" : removed + " removed";
            return T("맵 목록 새로 고침 — " + ko, "Map list updated — " + en);
        }

        /// <summary>모드가 봇을 직접 정해 설정이 안 먹는 경우의 안내.</summary>
        public static string ModeBotsNote(string modeKey)
        {
            if (modeKey == "rush")
                return T("\n※ 러시는 봇을 게임이 정해요 (3대3, 빈자리를 채워요)",
                         "\n* Rush picks its own bots (3v3, it fills the empty slots)");
            return RetakeBotsNote;
        }

        /// <summary>
        /// 창작마당 맵도 F10으로 간다. 그 맵이 있는 친구는 로딩 한 번으로 따라오지만, 없는 친구는
        /// 받겠냐는 창에서 받기를 누르면 서버를 떠나 받고 저절로 다시 붙지 않는다(실기).
        /// 주소는 그대로라 같은 링크로 다시 들어오면 된다.
        /// </summary>
        public static string WorkshopF10Note
        {
            get
            {
                return T("\n※ 창작마당 맵이 없는 친구는 받느라 한 번 나가요 — 다 받은 뒤 같은 링크로 다시 들어오면 돼요",
                         "\n* Friends without this workshop map leave once to download it — then rejoin with the same link");
            }
        }

        /// <summary>사이트에서 받아 온 안내문 한 줄(<see cref="Notices"/>). 앱에 박힌 안내와 같은 모양으로 붙인다.</summary>
        public static string NoticeLine(string text)
        {
            return T("\n※ " + text, "\n* " + text);
        }

        /// <summary>
        /// 윙맨에 들어간 직후의 첫 changelevel은 모드를 못 바꾸고 맵만 바꾼다 — 두 번째부터 바뀐다(실기).
        /// cfg로 두 번째를 자동으로 거는 길은 못 찾았다. 맵을 불러올 때 읽는 cfg는 전부 맵이 뜨기 전에 돈다.
        /// </summary>
        public static string WingmanLeaveF10Note
        {
            get
            {
                // 연달아 누르면 두 번째가 로딩 중에 묻힌다(실기) — 맵이 뜬 뒤라고 못박는다
                return T("\n※ 윙맨에서 다른 모드로 갈 땐 F10을 누르고, 맵이 뜬 뒤 한 번 더 눌러요 — 첫 번째는 맵만 바뀌어요",
                         "\n* Leaving Wingman for another mode: press F10, then again after the map loads — the first press only changes the map");
            }
        }

        public static string RetakeBotsNote
        {
            get
            {
                return T("\n※ 탈환은 봇을 게임이 정해요 (수비 테러리스트 봇)",
                         "\n* Retakes picks its own bots (defending Terrorist bots)");
            }
        }

        public static string OneSidedBotNote
        {
            get
            {
                return T(
                    "\n※ 한 팀으로 몰면 봇은 「사람 수 + 2」까지만 나와요\n" +
                    "   (다 채우려면 봇 팀을 「양쪽에 섞기」로)",

                    "\n* On one team, bots stop at \"humans + 2\"\n" +
                    "   (to fill every slot, set bot team to \"Mix both teams\")");
            }
        }

        public static string Launching(string mode, string map)
        {
            return T(
                "CS2 켜는 중...  (" + mode + " / " + map + ")\n\n" +
                "서버가 열리면 친구에게 보낼 참가 링크가\n자동으로 복사돼요. (1분 정도 걸려요)",

                "Launching CS2...  (" + mode + " / " + map + ")\n\n" +
                "Once the server is up, the join link is copied\nfor you automatically. (takes about a minute)");
        }

        public static string Cs2ClosedBeforeServer
        {
            get
            {
                return T("CS2가 꺼졌어요.\n다시 ▶ 버튼으로 열어주세요.",
                         "CS2 was closed.\nUse the ▶ button to open it again.");
            }
        }

        public static string ServerNotFound
        {
            get
            {
                return T("서버를 찾지 못했어요.\nCS2가 켜졌는지 확인하고 다시 눌러주세요.",
                         "Could not find the server.\nCheck that CS2 started, then press again.");
            }
        }

        public static string ServerOpened(bool copied, string link)
        {
            return T(
                (copied
                    ? "서버가 열렸어요! 참가 링크가 복사됐어요.\n카톡/디스코드에 Ctrl+V 로 보내세요.\n"
                    : "서버가 열렸어요!\n복사가 막혀서 아래 [참가 링크 복사]를 눌러주세요.\n") +
                "친구가 누르면 안내 페이지를 거쳐 바로 들어와요.\n\n" + link,

                (copied
                    ? "Server is open! The join link is copied.\nPaste it in your chat app with Ctrl+V.\n"
                    : "Server is open!\nCopying was blocked — press [Copy join link] below.\n") +
                "Your friend clicks it and walks straight in.\n\n" + link);
        }

        // ---------- 알림창 ----------

        public static string SteamNotFound { get { return T("Steam을 찾지 못했어요.", "Could not find Steam."); } }

        public static string NoMaps
        {
            get
            {
                return T("고를 수 있는 맵이 없어요.\nCS2 설치 폴더를 제대로 찾았는지 확인해 주세요.",
                         "No maps to choose from.\nCheck that the CS2 install folder was found correctly.");
            }
        }

        public static string RelaunchWarning
        {
            get
            {
                return T(
                    "지금 서버가 열려 있어요.\n\n" +
                    "새로 켜면 들어와 있는 친구들이 전부 끊겨요.\n" +
                    "맵·모드만 바꿀 거라면 [아니요]를 누르고 맵 안에서 F10을 쓰세요.\n\n" +
                    "그래도 CS2를 껐다가 새로 켤까요?",

                    "A server is open right now.\n\n" +
                    "Relaunching drops every friend who is already in.\n" +
                    "To change only the map or mode, press [No] and use F10 in game.\n\n" +
                    "Close CS2 and launch it again anyway?");
            }
        }

        public static string LinkCopied(bool copied, string link)
        {
            return T(
                (copied
                     ? "참가 링크가 복사됐어요!\n카톡/디스코드에 Ctrl+V 로 붙여넣으세요.\n\n"
                     : "복사가 막혔어요. 아래 주소를 직접 옮겨 주세요.\n\n") +
                link + "\n\n" +
                "친구가 링크를 누르면 안내 페이지가 열리고,\n" +
                "거기서 [게임 접속하기]를 누르면 바로 들어와요.\n" +
                "친구 쪽에 설치할 것도 콘솔 설정도 없어요.\n\n" + SharingWarning,

                (copied
                     ? "Join link copied!\nPaste it in your chat app with Ctrl+V.\n\n"
                     : "Copying was blocked. Please carry the link below over by hand.\n\n") +
                link + "\n\n" +
                "Your friend clicks the link, a short page opens,\n" +
                "and [Join the game] takes them straight in.\n" +
                "Nothing to install, no console setting on their side.\n\n" + SharingWarning);
        }

        public static string AddressCopied(bool copied, string command)
        {
            return T(
                (copied
                     ? "콘솔용 주소가 복사됐어요.\n\n"
                     : "복사가 막혔어요. 아래 주소를 직접 옮겨 주세요.\n\n") +
                command + "\n\n" +
                "친구가 게임 콘솔(~ 키)에 붙여넣는 방식이에요.\n" +
                "보통은 [참가 링크 복사] 쪽이 더 편해요.\n\n" + SharingWarning,

                (copied
                     ? "Console address copied.\n\n"
                     : "Copying was blocked. Please carry the address below over by hand.\n\n") +
                command + "\n\n" +
                "Your friend pastes this into the game console (~ key).\n" +
                "[Copy join link] is usually easier.\n\n" + SharingWarning);
        }

        public static string SharingWarning
        {
            get
            {
                return T(
                    "※ 주소를 아는 사람은 누구나 들어올 수 있어요.\n" +
                    "   공개된 곳에 올리지 말고 친구에게만 보내세요.",

                    "* Anyone who knows the address can join.\n" +
                    "   Send it to friends only, not somewhere public.");
            }
        }

        public static string Cs2Off
        {
            get
            {
                return T("CS2가 꺼져 있어요.\n▶ 버튼으로 서버를 열어주세요.",
                         "CS2 is not running.\nUse the ▶ button to open a server.");
            }
        }

        public static string Cs2NotOurs
        {
            get
            {
                return T("이 CS2는 앱으로 켠 게 아니라 주소를 읽을 수 없어요.\n\n▶ 버튼으로 다시 켜주세요.",
                         "This CS2 was not started by the app, so the address cannot be read.\n\n" +
                         "Please relaunch it with the ▶ button.");
            }
        }

        public static string NoServerOpen
        {
            get
            {
                return T("열려 있는 서버가 없어요.\n\n▶ 버튼으로 서버를 열어주세요.",
                         "No server is open.\n\nUse the ▶ button to open one.");
            }
        }

        public static string CannotOpenPage(string url)
        {
            return T("페이지를 열지 못했어요.\n주소를 복사했으니 브라우저에 붙여넣어 주세요.\n\n" + url,
                     "Could not open the page.\nThe address is copied — paste it in your browser.\n\n" + url);
        }

        public static string CannotOpenGuide(string url)
        {
            return T("사용법 페이지를 열지 못했어요.\n주소를 복사했으니 브라우저에 붙여넣어 주세요.\n\n" + url,
                     "Could not open the guide.\nThe address is copied — paste it in your browser.\n\n" + url);
        }

        // ---------- 시작할 때 ----------

        public static string SteamMissing
        {
            get
            {
                return T("Steam을 찾지 못했어요.\n\nSteam이 설치돼 있는지 확인해 주세요.",
                         "Could not find Steam.\n\nPlease check that Steam is installed.");
            }
        }

        public static string InstallDirMissing
        {
            get
            {
                return T(
                    "CS2 설치 폴더를 찾지 못했어요.\n\n" +
                    "다음 창에서 CS2가 설치된 폴더를 골라 주세요.\n" +
                    "(이름이 'Counter-Strike Global Offensive' 인 폴더예요)",

                    "Could not find the CS2 install folder.\n\n" +
                    "Please pick it in the next window.\n" +
                    "(the folder named 'Counter-Strike Global Offensive')");
            }
        }

        public static string PickInstallDir
        {
            get { return T("CS2 설치 폴더를 선택하세요", "Select the CS2 install folder"); }
        }

        public static string WrongInstallDir
        {
            get
            {
                return T(
                    "그 폴더에서는 CS2를 찾지 못했어요.\n\n" +
                    "Steam 라이브러리에서 CS2를 우클릭 → 관리 → 로컬 파일 보기 로\n" +
                    "열리는 폴더를 골라 주세요.",

                    "CS2 is not in that folder.\n\n" +
                    "In your Steam library, right-click CS2 → Manage → Browse local files,\n" +
                    "and pick the folder that opens.");
            }
        }

        public static string Crash(string type, string message)
        {
            return T(
                "문제가 생겨 앱을 열지 못했어요.\n\n" + type + "\n" + message + "\n\n" +
                "자세한 내용이 클립보드에 복사됐어요.\n만든 사람에게 붙여넣어 보내 주세요.",

                "Something went wrong and the app could not start.\n\n" + type + "\n" + message + "\n\n" +
                "The details are copied to your clipboard.\nPlease paste them to the developer.");
        }
    }
}
