using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CS2PracticeHost
{
    /// <summary>
    /// 받아 둔 창작마당 맵의 진짜 제목과 「어느 모드용인가」 태그. 제작자가 올릴 때 단 것이라
    /// 파일 이름으로 짐작하는 것보다 정확하다.
    ///
    /// 보내는 것은 구독 번호뿐이다 — 원래 공개된 값이고, 누가 켰는지는 보내지 않는다.
    /// 받아 온 것은 적어 두고 다음부터는 새로 구독한 번호만 물어본다.
    /// 인터넷이 없으면 적어 둔 것을 쓰고, 그것도 없으면 파일 이름으로 보여 준다.
    /// </summary>
    internal static class WorkshopInfo
    {
        private const string Api = "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";

        /// <summary>한 요청에 묶어 보내는 수. 구독이 많아도 몇 번이면 끝난다.</summary>
        private const int BatchSize = 50;

        private const int TimeoutMs = 8000;

        /// <summary>
        /// 화면(타일 이름·모드 거르기)이 읽고 뒤 작업(Steam에 묻기)이 채운다. 둘이 동시에 만지면 사전이 깨질 수 있어
        /// 잠그고 만진다(2026-11-30 코드 점검). Steam에 묻는 동안은 잠그지 않는다 — 화면이 기다리면 안 된다.
        /// </summary>
        private static readonly object Gate = new object();
        private static Dictionary<string, WorkshopItem> _known;

        public static WorkshopItem Of(string id)
        {
            lock (Gate)
            {
                Load();
                WorkshopItem item;
                return _known.TryGetValue(id, out item) ? item : null;
            }
        }

        /// <summary>아직 모르는 번호만 Steam에 물어본다. 돌려주는 값은 「새로 알아낸 게 있나」. 뒤에서 부른다.</summary>
        public static bool FetchMissing(IEnumerable<string> ids)
        {
            string[] missing;
            lock (Gate)
            {
                Load();
                // 그림 주소가 없는 것도 다시 묻는다 — 1.3.0이 적어 둔 것에는 그 칸이 없다
                missing = ids.Distinct()
                    .Where(id => !_known.ContainsKey(id) || _known[id].PreviewUrl == null).ToArray();
            }
            if (missing.Length == 0) return false;

            var learned = new List<WorkshopItem>();
            for (int at = 0; at < missing.Length; at += BatchSize)
                learned.AddRange(Ask(missing.Skip(at).Take(BatchSize).ToArray()));
            if (learned.Count == 0) return false;

            lock (Gate)
            {
                foreach (WorkshopItem item in learned) _known[item.Id] = item;
                Save();
            }
            return true;
        }

        // ---------- Steam ----------

        private static IEnumerable<WorkshopItem> Ask(string[] ids)
        {
            string body = "itemcount=" + ids.Length;
            for (int i = 0; i < ids.Length; i++)
                body += "&publishedfileids[" + i + "]=" + Uri.EscapeDataString(ids[i]);

            // 인터넷이 없거나 Steam이 답하지 않는 것은 앱을 못 쓸 이유가 아니다
            SteamReply reply = Parse<SteamReply>(Http.PostForm(Api, body, TimeoutMs), ReplySerializer);
            if (reply == null || reply.Response == null || reply.Response.Details == null) yield break;

            foreach (SteamDetail d in reply.Response.Details)
            {
                if (d == null || d.Result != 1 || d.Id == null) continue;   // 1이 「찾음」이다
                yield return new WorkshopItem
                {
                    Id = d.Id,
                    Title = d.Title,
                    Tags = d.Tags == null ? new string[0] : d.Tags.Where(t => t != null && t.Tag != null)
                                                                  .Select(t => t.Tag).ToArray(),
                    PreviewUrl = d.PreviewUrl,
                };
            }
        }

        private static T Parse<T>(string json, DataContractJsonSerializer serializer) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    return serializer.ReadObject(stream) as T;
            }
            catch (Exception) { return null; }
        }

        // ---------- 적어 두기 (Gate 안에서만 부른다) ----------

        private static string FilePath { get { return Path.Combine(AppFolder.Dir, "workshop.json"); } }

        private static void Load()
        {
            if (_known != null) return;
            _known = new Dictionary<string, WorkshopItem>();
            // 없거나 깨졌으면 빈 채로 시작한다
            var saved = Parse<WorkshopCache>(AtomicFile.ReadText(FilePath), CacheSerializer);
            if (saved != null && saved.Items != null)
                foreach (WorkshopItem item in saved.Items.Where(i => i != null && i.Id != null))
                    _known[item.Id] = item;
        }

        private static void Save()
        {
            using (var stream = new MemoryStream())
            {
                CacheSerializer.WriteObject(stream, new WorkshopCache { Items = _known.Values.ToArray() });
                AtomicFile.Write(FilePath, stream.ToArray());
            }
        }

        /// <summary>확인기에서 쓴다. 적어 둔 것을 비워 다음 읽기가 파일을 다시 보게 한다.</summary>
        internal static void Forget() { lock (Gate) _known = null; }

        private static readonly DataContractJsonSerializer CacheSerializer =
            new DataContractJsonSerializer(typeof(WorkshopCache));

        private static readonly DataContractJsonSerializer ReplySerializer =
            new DataContractJsonSerializer(typeof(SteamReply));
    }

    [DataContract]
    internal sealed class WorkshopItem
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "title")] public string Title { get; set; }
        [DataMember(Name = "tags")] public string[] Tags { get; set; }

        /// <summary>제작자가 올린 대표 그림. 1.3.0까지는 안 받아서 그때 적어 둔 것에는 없다.</summary>
        [DataMember(Name = "preview")] public string PreviewUrl { get; set; }

        public bool HasTag(string tag)
        {
            return Tags != null && Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
        }
    }

    [DataContract]
    internal sealed class WorkshopCache
    {
        [DataMember(Name = "items")] public WorkshopItem[] Items { get; set; }
    }

    // ---------- Steam이 돌려주는 모양 ----------

    [DataContract]
    internal sealed class SteamReply
    {
        [DataMember(Name = "response")] public SteamResponse Response { get; set; }
    }

    [DataContract]
    internal sealed class SteamResponse
    {
        [DataMember(Name = "publishedfiledetails")] public SteamDetail[] Details { get; set; }
    }

    [DataContract]
    internal sealed class SteamDetail
    {
        [DataMember(Name = "publishedfileid")] public string Id { get; set; }
        [DataMember(Name = "result")] public int Result { get; set; }
        [DataMember(Name = "title")] public string Title { get; set; }
        [DataMember(Name = "tags")] public SteamTag[] Tags { get; set; }
        [DataMember(Name = "preview_url")] public string PreviewUrl { get; set; }
    }

    [DataContract]
    internal sealed class SteamTag
    {
        [DataMember(Name = "tag")] public string Tag { get; set; }
    }
}
