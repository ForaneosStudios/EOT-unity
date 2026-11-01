#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace AutoSprite.Editor
{
    public class AutoSpriteWindow : EditorWindow
    {
        private AutoSpriteSettings _settings;
        private AutoSpriteClient _client;

        private Vector2 _scroll;
        private string _statusMessage;
        private MessageType _statusType = MessageType.None;
        private bool _isBusy;

        private readonly List<AutoSpriteClient.CharacterInfo> _characters = new List<AutoSpriteClient.CharacterInfo>();
        private readonly List<AutoSpriteClient.CharacterInfo> _filteredCharacters = new List<AutoSpriteClient.CharacterInfo>();
        private string _nextCharactersCursor;
        private bool _isFetchingCharacters;
        private readonly Dictionary<string, bool> _characterFoldouts = new Dictionary<string, bool>();
        private string _searchTerm = string.Empty;
        private bool _showApiKey;

        private const int CharactersPageSize = 20;
        private static readonly string ImportedRootFsPath = Path.Combine(Application.dataPath, "AutoSprite", "Imported");

        [MenuItem("Window/AutoSprite")]
        public static void ShowWindow()
        {
            var win = GetWindow<AutoSpriteWindow>();
            win.titleContent = new GUIContent("AutoSprite");
            win.minSize = new Vector2(420f, 420f);
            win.Show();
        }

        private void OnEnable()
        {
            _settings = AutoSpriteSettings.LoadOrCreate();
            BuildClient();
        }

        private void BuildClient()
        {
            if (string.IsNullOrEmpty(_settings.baseUrl) ||
                !_settings.baseUrl.Equals(AutoSpriteSettings.ProductionApiBase, StringComparison.OrdinalIgnoreCase))
            {
                _settings.baseUrl = AutoSpriteSettings.ProductionApiBase;
                AutoSpriteSettings.Save(_settings);
            }

            ResetCloudCache();
            _client = new AutoSpriteClient(
                () => _settings.baseUrl,
                () =>
                {
                    if (string.IsNullOrEmpty(_settings.apiKey)) return null;
                    return _settings.apiKey.Trim();
                });
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                DrawHeader();
                EditorGUILayout.Space(6f);

                using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
                {
                    _scroll = scroll.scrollPosition;

                    DrawAuth();
                    EditorGUILayout.Space(8f);

                    DrawCharacterBrowser();
                }

                DrawStatusBar();
            }
        }

        private void DrawHeader()
        {
            GUILayout.Label("🧪 AutoSprite for Unity", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("autosprite.io", EditorStyles.linkLabel))
                {
                    Application.OpenURL("https://www.autosprite.io");
                }

                GUILayout.FlexibleSpace();
            }

            EditorGUILayout.LabelField(
                "Sprite to spritesheet in seconds. Turn a single image into fully animated spritesheets — idle, walk, run, jump, or any custom animation you can imagine.",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("🚀 Getting Started", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("• Create a free account at:", GUILayout.ExpandWidth(false));
            if (GUILayout.Button("autosprite.io", EditorStyles.linkLabel, GUILayout.ExpandWidth(false)))
            {
                Application.OpenURL("https://www.autosprite.io");
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("• Generate your character, animations, and spritesheets in the web app.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("• Go to:", GUILayout.ExpandWidth(false));
            if (GUILayout.Button("autosprite.io/apikey", EditorStyles.linkLabel, GUILayout.ExpandWidth(false)))
            {
                Application.OpenURL("https://www.autosprite.io/apikey");
            }
            EditorGUILayout.LabelField("to create your API key.", EditorStyles.wordWrappedLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("• Paste the API key into the field below.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("• Click Get Characters to import your assets into Unity.", EditorStyles.wordWrappedLabel);
        }

        private void DrawAuth()
        {
            EditorGUILayout.LabelField("🔐 API Authentication", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Paste your AutoSprite API key below to browse and import your characters — no need to leave Unity.",
                EditorStyles.wordWrappedLabel);

            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Create API Key", EditorStyles.linkLabel))
                    {
                        Application.OpenURL("https://www.autosprite.io/apikey");
                    }

                    GUILayout.FlexibleSpace();
                }

                EditorGUILayout.Space(2f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("API Key", GUILayout.Width(60f));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var value = _showApiKey
                            ? EditorGUILayout.TextField(_settings.apiKey ?? string.Empty)
                            : EditorGUILayout.PasswordField(_settings.apiKey ?? string.Empty);
                        if (EditorGUI.EndChangeCheck())
                        {
                            _settings.apiKey = value.Trim();
                            AutoSpriteSettings.Save(_settings);
                        }

                        if (GUILayout.Button(_showApiKey ? "Hide" : "Show", GUILayout.Width(52f)))
                        {
                            _showApiKey = !_showApiKey;
                            GUI.FocusControl(null);
                        }
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Endpoint: {AutoSpriteSettings.ProductionApiBase}", EditorStyles.miniLabel);
                }
            }
        }

        private void DrawCharacterBrowser()
        {
            EditorGUILayout.LabelField("🧙 Character Browser", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(
                    "Use the tool below to fetch your characters and import spritesheets directly into this project.",
                    EditorStyles.wordWrappedLabel);

                if (_client == null)
                {
                    EditorGUILayout.HelpBox(
                        "Configure the API settings above to enable cloud imports.",
                        MessageType.Info);
                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    GUILayout.Label("🔍", GUILayout.Width(18f));
                    _searchTerm = GUILayout.TextField(_searchTerm, EditorStyles.toolbarSearchField);
                    if (EditorGUI.EndChangeCheck())
                    {
                        ApplyCharacterFilter();
                    }

                    using (new EditorGUI.DisabledScope(_isBusy || string.IsNullOrEmpty(_settings.apiKey)))
                    {
                        if (GUILayout.Button("Get Characters", GUILayout.Width(120f), GUILayout.Height(24f)))
                        {
                            FetchCharacters(reset: true);
                        }

                        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_nextCharactersCursor) || _isFetchingCharacters))
                        {
                            if (GUILayout.Button("Load More", GUILayout.Width(90f), GUILayout.Height(24f)))
                            {
                                FetchCharacters(reset: false);
                            }
                        }
                    }
                }

                if (_isFetchingCharacters)
                {
                    EditorGUILayout.LabelField("Loading characters...", EditorStyles.miniLabel);
                }

                if (_filteredCharacters.Count == 0 && !_isFetchingCharacters)
                {
                    var message = string.IsNullOrEmpty(_searchTerm)
                        ? "No characters yet. Click Get Characters or create one in the AutoSprite web app."
                        : "No matches. Clear the search or import new spritesheets on autosprite.io.";
                    EditorGUILayout.HelpBox(message, MessageType.Info);
                }

                foreach (var character in _filteredCharacters)
                {
                    DrawCharacterEntry(character);
                }
            }
        }

        private void DrawCharacterEntry(AutoSpriteClient.CharacterInfo character)
        {
            if (character == null)
                return;

            var spritesheets = character.spritesheets ?? Array.Empty<AutoSpriteClient.SpritesheetInfo>();
            var foldout = GetCharacterFoldout(character.id);
            var displayName = GetCharacterDisplayName(character);

            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var updatedFoldout = EditorGUILayout.Foldout(foldout, $"{displayName} ({spritesheets.Length})", true);
                    if (updatedFoldout != foldout)
                    {
                        SetCharacterFoldout(character.id, updatedFoldout);
                        foldout = updatedFoldout;
                    }

                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(_isBusy || spritesheets.Length == 0))
                    {
                        if (GUILayout.Button("Import All", GUILayout.Width(100f)))
                        {
                            ImportAllSpritesheets(character);
                        }
                    }
                }

                if (!foldout)
                    return;

                EditorGUI.indentLevel++;
                if (spritesheets.Length == 0)
                {
                    EditorGUILayout.LabelField("No animations yet. Create more on autosprite.io.", EditorStyles.miniLabel);
                }
                else
                {
                    foreach (var sheet in spritesheets)
                    {
                        DrawSpritesheetRow(character, sheet);
                    }
                }

                EditorGUI.indentLevel--;
            }
        }

        private void DrawSpritesheetRow(AutoSpriteClient.CharacterInfo character, AutoSpriteClient.SpritesheetInfo sheet)
        {
            if (sheet == null)
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(FormatSpritesheetLabel(sheet), GUILayout.MaxWidth(260f));
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_isBusy))
                {
                    if (GUILayout.Button("Import", GUILayout.Width(80f)))
                    {
                        ImportSpritesheet(character, sheet);
                    }
                }
            }
        }

        private void ResetCloudCache()
        {
            _characters.Clear();
            _filteredCharacters.Clear();
            _characterFoldouts.Clear();
            _nextCharactersCursor = null;
            ApplyCharacterFilter();
        }

        private static string EnsureImportedFolder()
        {
            Directory.CreateDirectory(ImportedRootFsPath);
            return ImportedRootFsPath;
        }

        private async void FetchCharacters(bool reset)
        {
            if (_client == null)
            {
                ShowStatus("Client not configured. Check API settings.", MessageType.Error);
                return;
            }

            if (_isFetchingCharacters)
                return;

            if (string.IsNullOrEmpty(_settings.apiKey))
            {
                ShowStatus("Enter an API key to fetch characters.", MessageType.Warning);
                return;
            }

            try
            {
                _isFetchingCharacters = true;
                if (reset)
                {
                    ResetCloudCache();
                    ShowStatus("Fetching characters...", MessageType.Info);
                }
                else
                {
                    ShowStatus("Loading more characters...", MessageType.Info);
                }

                var cursor = reset ? null : _nextCharactersCursor;
                var page = await _client.GetCharactersAsync(CharactersPageSize, cursor);

                if (page?.Characters != null && page.Characters.Count > 0)
                {
                    _characters.AddRange(page.Characters);
                    _nextCharactersCursor = page.NextCursor;
                }
                else if (reset)
                {
                    _nextCharactersCursor = null;
                }

                ApplyCharacterFilter();

                if (page?.Characters == null || page.Characters.Count == 0)
                {
                    if (!reset)
                        _nextCharactersCursor = null;

                    ShowStatus(reset ? "No characters found." : "No additional characters.", MessageType.Info);
                }
                else
                {
                    var msg = reset
                        ? $"Loaded {page.Characters.Count} character(s)."
                        : $"Loaded {page.Characters.Count} more character(s).";
                    ShowStatus(msg, MessageType.Info);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                ShowStatus($"Character fetch failed: {ex.Message}", MessageType.Error);
            }
            finally
            {
                _isFetchingCharacters = false;
            }
        }

        private void ApplyCharacterFilter()
        {
            _filteredCharacters.Clear();

            if (_characters.Count == 0)
                return;

            if (string.IsNullOrWhiteSpace(_searchTerm))
            {
                _filteredCharacters.AddRange(_characters);
            }
            else
            {
                var query = _searchTerm.Trim().ToLowerInvariant();
                _filteredCharacters.AddRange(_characters.Where(c =>
                {
                    var display = GetCharacterDisplayName(c).ToLowerInvariant();
                    return display.Contains(query);
                }));
            }
        }

        private async void ImportSpritesheet(AutoSpriteClient.CharacterInfo character, AutoSpriteClient.SpritesheetInfo sheet)
        {
            if (_client == null)
            {
                ShowStatus("Client not configured. Check API settings.", MessageType.Error);
                return;
            }

            if (character == null || sheet == null)
                return;

            try
            {
                _isBusy = true;
                var label = FormatSpritesheetLabel(sheet);
                var characterName = GetCharacterDisplayName(character);
                ShowStatus($"Importing {label} for {characterName}...", MessageType.Info);

                var result = await ImportSpritesheetAsync(character, sheet);

                AssetDatabase.Refresh();
                ShowStatus($"Imported {label} for {characterName}.", MessageType.Info);
                PingImportedFolder(result.AssetFolderPath);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                ShowStatus($"Import failed: {ex.Message}", MessageType.Error);
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async void ImportAllSpritesheets(AutoSpriteClient.CharacterInfo character)
        {
            if (_client == null)
            {
                ShowStatus("Client not configured. Check API settings.", MessageType.Error);
                return;
            }

            var sheets = character?.spritesheets;
            if (sheets == null || sheets.Length == 0)
            {
                ShowStatus("Character has no animations to import.", MessageType.Info);
                return;
            }

            var characterName = GetCharacterDisplayName(character);

            try
            {
                _isBusy = true;
                ShowStatus($"Importing {sheets.Length} animation(s) for {characterName}...", MessageType.Info);

                SpriteSheetImporter.ImportResult lastResult = default;
                foreach (var sheet in sheets)
                {
                    lastResult = await ImportSpritesheetAsync(character, sheet);
                }

                AssetDatabase.Refresh();
                if (!string.IsNullOrEmpty(lastResult.AssetFolderPath))
                {
                    PingImportedFolder(lastResult.AssetFolderPath);
                }

                ShowStatus($"Imported {sheets.Length} animation(s) for {characterName}.", MessageType.Info);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                ShowStatus($"Import failed: {ex.Message}", MessageType.Error);
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task<SpriteSheetImporter.ImportResult> ImportSpritesheetAsync(
            AutoSpriteClient.CharacterInfo character,
            AutoSpriteClient.SpritesheetInfo sheet)
        {
            if (_client == null)
                throw new InvalidOperationException("Client not configured.");

            if (sheet == null)
                throw new ArgumentNullException(nameof(sheet));

            var pngBytes = await _client.DownloadBinaryAsync(sheet.sheetUrl);
            var atlasJson = await _client.DownloadTextAsync(sheet.atlasUrl);

            var outRoot = EnsureImportedFolder();

            var characterLabel = SanitizeForFileName(GetCharacterDisplayName(character));
            var kindLabel = SanitizeForFileName(GetSheetName(sheet));
            var directionLabel = string.IsNullOrEmpty(sheet.direction) ? string.Empty : $"_{SanitizeForFileName(sheet.direction)}";
            var folderHint = $"{characterLabel}_{kindLabel}{directionLabel}";

            return SpriteSheetImporter.ImportSpritesheetFromBytes(
                pngBytes,
                atlasJson,
                outRoot,
                folderHint,
                true);
        }

        private bool GetCharacterFoldout(string characterId)
        {
            if (string.IsNullOrEmpty(characterId))
                characterId = "default";

            return _characterFoldouts.TryGetValue(characterId, out var value) && value;
        }

        private void SetCharacterFoldout(string characterId, bool value)
        {
            if (string.IsNullOrEmpty(characterId))
                characterId = "default";

            _characterFoldouts[characterId] = value;
        }

        private static string GetCharacterDisplayName(AutoSpriteClient.CharacterInfo character)
        {
            if (character == null)
                return "Character";

            if (!string.IsNullOrWhiteSpace(character.name))
                return character.name;

            if (!string.IsNullOrWhiteSpace(character.id))
                return character.id;

            return "Character";
        }

        private static string FormatSpritesheetLabel(AutoSpriteClient.SpritesheetInfo sheet)
        {
            if (sheet == null)
                return "Animation";

            var direction = string.IsNullOrEmpty(sheet.direction) ? string.Empty : $" ({sheet.direction})";
            return $"{GetSheetName(sheet)}{direction}";
        }

        // Custom animations all share kind "custom"; the API's label field carries their real name.
        private static string GetSheetName(AutoSpriteClient.SpritesheetInfo sheet)
        {
            if (!string.IsNullOrWhiteSpace(sheet?.label))
                return sheet.label;

            return sheet?.kind ?? "Animation";
        }

        private static string SanitizeForFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                raw = raw.Replace(c, '_');
            }

            return raw.Replace(' ', '_');
        }

        private static void PingImportedFolder(string assetFolderPath)
        {
            var assetObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetFolderPath);
            if (assetObj != null)
            {
                EditorGUIUtility.PingObject(assetObj);
            }
        }

        private void DrawStatusBar()
        {
            if (_statusType == MessageType.None || string.IsNullOrEmpty(_statusMessage))
                return;

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(_statusMessage, _statusType);
        }

        private void ShowStatus(string message, MessageType type)
        {
            _statusMessage = message;
            _statusType = type;
            Repaint();
            Debug.Log($"[AutoSprite] {message}");
        }
    }
}
#endif
