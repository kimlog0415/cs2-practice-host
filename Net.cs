using System;
using System.IO;
using System.Net;
using System.Text;

namespace CS2PracticeHost
{
    /// <summary>우리 사이트 주소. 설명서·참가 페이지·목록 파일이 다 여기 있다.</summary>
    internal static class Links
    {
        public const string Base = "https://cs2.logstone.net";
        public const string Maps = Base + "/maps.json";
        public const string Notices = Base + "/notices.json";

        /// <summary>친구가 받는 참가 페이지. 뒤에 서버 주소를 붙인다.</summary>
        public const string Join = Base + "/j/?a=";

        public static string Home(bool english) { return Base + "/" + (english ? "?lang=en" : ""); }
    }

    /// <summary>
    /// 인터넷 요청 한곳. 다섯 군데(사이트 목록·안내문·업데이트·Steam 정보·그림)가 같은 설정을 하나씩 들고 있었다
    /// (2026-11-30 코드 점검). 실패하면 예외 대신 null·false — 인터넷이 없어도 앱은 쓴다.
    /// </summary>
    internal static class Http
    {
        /// <summary>GitHub은 이게 없으면 거절한다. Steam·사이트에도 같이 보낸다.</summary>
        private const string UserAgent = "CS2PracticeHost";

        /// <summary>작은 JSON(공지·맵 목록·새 버전). 인터넷이 없으면 금방 포기하고 저장해 둔 것을 쓴다.</summary>
        public const int SmallTimeoutMs = 5000;

        /// <summary>타일용 작은 그림.</summary>
        public const int ImageTimeoutMs = 8000;

        /// <summary>그림 보기용 큰 그림(1280×720). 창이 「불러오는 중」을 보여 주며 기다린다.</summary>
        public const int LargeImageTimeoutMs = 15000;

        static Http()
        {
            // .NET Framework 4.8의 기본값이 옛 프로토콜이라 GitHub·Steam이 거절한다
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        private static HttpWebRequest Make(string url, int timeoutMs)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = UserAgent;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            return request;
        }

        /// <summary>글로 받는다. 못 받으면 null.</summary>
        public static string GetString(string url, int timeoutMs)
        {
            try
            {
                using (WebResponse response = Make(url, timeoutMs).GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        /// <summary>바이트로 받는다(그림 보기의 큰 그림 — 파일로 남기지 않는다). 못 받으면 null.</summary>
        public static byte[] GetBytes(string url, int timeoutMs)
        {
            try
            {
                using (WebResponse response = Make(url, timeoutMs).GetResponse())
                using (Stream from = response.GetResponseStream())
                using (var to = new MemoryStream())
                {
                    from.CopyTo(to);
                    return to.ToArray();
                }
            }
            catch (Exception) { return null; }
        }

        /// <summary>폼 꼴(`a=1&amp;b=2`)로 보내고 답을 글로 받는다. 못 받으면 null.</summary>
        public static string PostForm(string url, string body, int timeoutMs)
        {
            try
            {
                HttpWebRequest request = Make(url, timeoutMs);
                request.Method = "POST";
                request.ContentType = "application/x-www-form-urlencoded";
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                request.ContentLength = bytes.Length;
                using (Stream send = request.GetRequestStream()) send.Write(bytes, 0, bytes.Length);

                using (WebResponse response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// 파일로 받는다. 받다가 끊긴 파일이 제 이름으로 남지 않게, 다 받은 뒤에야 제 이름을 붙인다.
        /// </summary>
        public static bool Download(string url, string path, int timeoutMs)
        {
            string temp = path + ".part";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (WebResponse response = Make(url, timeoutMs).GetResponse())
                using (Stream from = response.GetResponseStream())
                using (FileStream to = File.Create(temp))
                    from.CopyTo(to);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch (Exception)
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
                return false;
            }
        }
    }

    /// <summary>
    /// 앱 폴더에 적어 두는 파일. 쓰는 중에 끊겨도(끄기·강제 종료) 깨진 파일이 남지 않게
    /// 다 쓴 임시 파일로 바꿔치기한다 — 설정 파일만 그렇게 하고 나머지는 바로 쓰고 있었다(2026-11-30 코드 점검).
    /// </summary>
    internal static class AtomicFile
    {
        public static bool Write(string path, byte[] bytes)
        {
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception) { return false; }   // 못 적어도 이번 실행에는 쓴다
        }

        public static bool WriteText(string path, string text)
        {
            return Write(path, Encoding.UTF8.GetBytes(text));
        }

        /// <summary>없거나 못 읽으면 null.</summary>
        public static string ReadText(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null; }
            catch (Exception) { return null; }
        }
    }

    /// <summary>
    /// 사이트에서 받는 작은 글 파일(맵 목록·안내문)을 적어 두는 자리. 받은 것이 전과 같으면 안 적고 「안 바뀜」이라고 답한다.
    /// 「받아서 → 비교해서 → 적는」 같은 흐름이 두 군데 있었다(2026-11-30 코드 점검).
    /// </summary>
    internal sealed class SavedCopy
    {
        private readonly string _name;

        public SavedCopy(string fileName) { _name = fileName; }

        private string FilePath { get { return Path.Combine(AppFolder.Dir, _name); } }

        public string Read() { return AtomicFile.ReadText(FilePath); }

        /// <summary>전과 다르면 적고 true. 같으면 false.</summary>
        public bool Replace(string text)
        {
            if (text == Read()) return false;
            AtomicFile.WriteText(FilePath, text);
            return true;
        }
    }
}
