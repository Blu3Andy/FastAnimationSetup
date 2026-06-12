using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ExtractHumanoidAnimation
{
    private const string MenuPath = "Assets/Fast Animation Setup/Extract Humanoid Animation";

    [MenuItem(MenuPath)]
    private static void SetAsHumanoid()
    {
        var preparedAssets = new List<FbxAssetInfo>();
        int assetsFailed = 0;

        foreach (var obj in Selection.objects)
        {
            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (!IsFbxFile(assetPath))
                continue;

            var info = PrepareFbxAsset(assetPath);
            if (info != null && info.Clips.Count > 0)
                preparedAssets.Add(info);
            else
                assetsFailed++;
        }

        if (preparedAssets.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Fast Animation Setup",
                "No valid FBX assets with animation clips were found or assets could not be prepared.",
                "OK"
            );
            return;
        }

        FastAnimationSetupWindow.ShowWindow(preparedAssets, assetsFailed);
    }

    private static FbxAssetInfo PrepareFbxAsset(string assetPath)
    {
        try
        {
            var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
                return null;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();

            var clipNames = importer.defaultClipAnimations?
                .Select(c => c.name)
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (clipNames == null || clipNames.Length == 0)
                return null;

            var allClips = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<AnimationClip>()
                .Where(c => !string.IsNullOrEmpty(c.name))
                .Where(c => !c.hideFlags.HasFlag(HideFlags.HideAndDontSave))
                .ToArray();

            var clipInfos = clipNames
                .Where(name => allClips.Any(clip => clip.name == name))
                .Select(name => new ClipInfo { OriginalName = name, OutputName = name })
                .ToList();

            if (clipInfos.Count == 0)
                return null;

            return new FbxAssetInfo
            {
                AssetPath = assetPath,
                AssetFolder = Path.GetDirectoryName(assetPath)?.Replace("\\", "/") ?? "Assets",
                Clips = clipInfos
            };
        }
        catch
        {
            return null;
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool SetAsHumanoidValidate()
    {
        foreach (var obj in Selection.objects)
        {
            if (IsFbxFile(AssetDatabase.GetAssetPath(obj)))
                return true;
        }

        return false;
    }

    private static bool IsFbxFile(string assetPath)
    {
        return !string.IsNullOrEmpty(assetPath)
            && Path.GetExtension(assetPath).Equals(".fbx", StringComparison.OrdinalIgnoreCase);
    }

    private static AnimationClip LoadClip(string assetPath, string clipName)
    {
        return AssetDatabase.LoadAllAssetsAtPath(assetPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == clipName && !c.hideFlags.HasFlag(HideFlags.HideAndDontSave));
    }

    private static string SanitizeAssetName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "Animation";

        foreach (char invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');

        return name.Trim();
    }

    private class FbxAssetInfo
    {
        public string AssetPath;
        public string AssetFolder;
        public List<ClipInfo> Clips;
    }

    private class ClipInfo
    {
        public string OriginalName;
        public string OutputName;
    }

    private class FastAnimationSetupWindow : EditorWindow
    {
        private const string WindowTitle = "Fast Animation Setup";

        private Vector2 _scroll;
        private bool _deleteOriginalFbx;
        private string _customFolder = string.Empty;
        private string _customFolderDisplay = string.Empty;
        private List<FbxAssetInfo> _assetInfos;
        private int _initialFailedCount;

        public static void ShowWindow(List<FbxAssetInfo> assetInfos, int failedCount)
        {
            var window = GetWindow<FastAnimationSetupWindow>(true, WindowTitle, true);
            window._assetInfos = assetInfos;
            window._initialFailedCount = failedCount;
            window._deleteOriginalFbx = false;
            window._customFolder = string.Empty;
            window._customFolderDisplay = string.Empty;
            window.minSize = new Vector2(500, 400);
            window.Show();
        }

        private void OnGUI()
        {
            if (_assetInfos == null || _assetInfos.Count == 0)
            {
                EditorGUILayout.LabelField("No FBX assets available for extraction.");
                if (GUILayout.Button("Close"))
                    Close();
                return;
            }

            EditorGUILayout.HelpBox(
                "Review the animations below and change output names if needed. " +
                "Choose a folder to save all extracted clips, or leave blank to save next to each FBX.",
                MessageType.Info
            );

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            foreach (var assetInfo in _assetInfos)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(Path.GetFileName(assetInfo.AssetPath), EditorStyles.boldLabel);

                foreach (var clipInfo in assetInfo.Clips)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(clipInfo.OriginalName, GUILayout.Width(150));
                    clipInfo.OutputName = EditorGUILayout.TextField(Path.GetFileNameWithoutExtension(assetInfo.AssetPath));
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            _deleteOriginalFbx = EditorGUILayout.Toggle("Delete original FBX files", _deleteOriginalFbx);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Save folder", GUILayout.Width(80));
            _customFolderDisplay = EditorGUILayout.TextField(_customFolderDisplay);
            if (GUILayout.Button("Browse", GUILayout.Width(80)))
            {
                string selected = EditorUtility.OpenFolderPanel("Select Project Folder", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(selected))
                {
                    var normalized = selected.Replace("\\", "/");
                    var projectRoot = Application.dataPath.Replace("\\", "/");
                    if (normalized.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        _customFolder = "Assets" + normalized.Substring(projectRoot.Length);
                        _customFolderDisplay = _customFolder;
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("Invalid Folder", "Please select a folder inside the Unity project.", "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("If no folder is selected, animations will be saved alongside each source FBX file.", MessageType.None);
            EditorGUILayout.Space();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel"))
            {
                Close();
                return;
            }

            if (GUILayout.Button("Extract Animations"))
            {
                ExtractAnimationsFromAssets();
                Close();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void ExtractAnimationsFromAssets()
        {
            int assetsProcessed = 0;
            int assetsFailed = _initialFailedCount;
            int animationsExtracted = 0;

            foreach (var assetInfo in _assetInfos)
            {
                bool assetSuccess = true;

                foreach (var clipInfo in assetInfo.Clips)
                {
                    var clip = LoadClip(assetInfo.AssetPath, clipInfo.OriginalName);
                    if (clip == null)
                    {
                        assetSuccess = false;
                        continue;
                    }

                    string fileName = SanitizeAssetName(clipInfo.OutputName);
                    if (!fileName.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                        fileName += ".anim";

                    string targetFolder = string.IsNullOrEmpty(_customFolder) ? assetInfo.AssetFolder : _customFolder;
                    if (!AssetDatabase.IsValidFolder(targetFolder))
                        targetFolder = assetInfo.AssetFolder;

                    string newPath = Path.Combine(targetFolder, fileName).Replace("\\", "/");
                    newPath = AssetDatabase.GenerateUniqueAssetPath(newPath);

                    var clipCopy = Instantiate(clip);
                    clipCopy.name = Path.GetFileNameWithoutExtension(fileName);
                    AssetDatabase.CreateAsset(clipCopy, newPath);
                    animationsExtracted++;
                }

                if (_deleteOriginalFbx)
                {
                    if (!AssetDatabase.DeleteAsset(assetInfo.AssetPath))
                        assetSuccess = false;
                }

                if (assetSuccess)
                    assetsProcessed++;
                else
                    assetsFailed++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = $"Processed {assetsProcessed} FBX asset(s) successfully.\n" +
                             $"Failed: {assetsFailed}.\n" +
                             $"Extracted {animationsExtracted} animation clip(s).";
            if (_deleteOriginalFbx)
                summary += "\nDeleted original FBX file(s).";

            EditorUtility.DisplayDialog("Fast Animation Setup", summary, "OK");
        }
    }
}