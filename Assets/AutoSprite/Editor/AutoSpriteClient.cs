#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace AutoSprite.Editor
{
    public class AutoSpriteClient
    {
        private readonly Func<string> _getBaseUrl;
        private readonly Func<string> _getApiKey;

        public AutoSpriteClient(Func<string> getBaseUrl, Func<string> getApiKey)
        {
            _getBaseUrl = getBaseUrl ?? throw new ArgumentNullException(nameof(getBaseUrl));
            _getApiKey = getApiKey ?? throw new ArgumentNullException(nameof(getApiKey));
        }

        [Serializable] public class SpritesheetInfo
        {
            public string id;
            public string kind;
            public string label;
            public string direction;
            public string sheetUrl;
            public string atlasUrl;
            public string createdAt;
        }

        [Serializable] public class CharacterInfo
        {
            public string id;
            public string name;
            public string createdAt;
            public string baseImage;
            public string thumbnail;
            public SpritesheetInfo[] spritesheets;
        }

        [Serializable] private class ListCharactersResponse
        {
            public CharacterInfo[] items;
            public int count;
            public string nextCursor;
        }

        public class CharacterPage
        {
            public List<CharacterInfo> Characters;
            public string NextCursor;
        }

        private string BuildUrl(string relativePath, bool allowAbsolute = false)
        {
            if (string.IsNullOrEmpty(relativePath))
                throw new ArgumentException("Relative path cannot be empty.", nameof(relativePath));

            if (allowAbsolute && Uri.IsWellFormedUriString(relativePath, UriKind.Absolute))
                return relativePath;

            var baseUrl = _getBaseUrl?.Invoke();
            if (string.IsNullOrEmpty(baseUrl))
                throw new InvalidOperationException("API base URL is not configured.");

            var trimmedBase = baseUrl.TrimEnd('/');
            var trimmedPath = relativePath.StartsWith("/") ? relativePath : "/" + relativePath;
            return $"{trimmedBase}{trimmedPath}";
        }

        private void AttachAuth(UnityWebRequest request)
        {
            var apiKey = _getApiKey?.Invoke();
            if (string.IsNullOrEmpty(apiKey))
                return;

            request.SetRequestHeader("Authorization", $"Bearer {apiKey}");
        }

        public async Task<CharacterPage> GetCharactersAsync(int limit, string cursor)
        {
            limit = Mathf.Clamp(limit <= 0 ? 20 : limit, 1, 100);
            var query = $"/api/external/characters?limit={limit}";
            if (!string.IsNullOrEmpty(cursor))
                query += $"&cursor={UnityWebRequest.EscapeURL(cursor)}";

            var url = BuildUrl(query);
            using var request = UnityWebRequest.Get(url);
            request.SetRequestHeader("Accept", "application/json");
            AttachAuth(request);

            var op = request.SendWebRequest();
            while (!op.isDone)
            {
                await Task.Yield();
            }

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"GetCharacters failed: {request.responseCode} {request.error}");

            var response = JsonUtility.FromJson<ListCharactersResponse>(request.downloadHandler.text);
            var characters = new List<CharacterInfo>();
            if (response?.items != null)
            {
                foreach (var item in response.items)
                {
                    if (item != null)
                        characters.Add(item);
                }
            }

            return new CharacterPage
            {
                Characters = characters,
                NextCursor = response?.nextCursor
            };
        }

        public async Task<byte[]> DownloadBinaryAsync(string url)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentNullException(nameof(url));

            var resolvedUrl = BuildUrl(url, allowAbsolute: true);
            using var request = UnityWebRequest.Get(resolvedUrl);
            request.downloadHandler = new DownloadHandlerBuffer();
            AttachAuth(request);

            var op = request.SendWebRequest();
            while (!op.isDone)
            {
                await Task.Yield();
            }

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Download binary failed: {request.responseCode} {request.error}");

            return request.downloadHandler.data;
        }

        public async Task<string> DownloadTextAsync(string url)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentNullException(nameof(url));

            var resolvedUrl = BuildUrl(url, allowAbsolute: true);
            using var request = UnityWebRequest.Get(resolvedUrl);
            AttachAuth(request);

            var op = request.SendWebRequest();
            while (!op.isDone)
            {
                await Task.Yield();
            }

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Download text failed: {request.responseCode} {request.error}");

            return request.downloadHandler.text;
        }
    }
}
#endif
