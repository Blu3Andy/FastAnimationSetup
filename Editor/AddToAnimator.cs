using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class AddToAnimator
{
    private const string MenuPath = "Assets/Fast Animation Setup/Add to Animator";

    [MenuItem(MenuPath)]
    private static void AddToAnimatorMenuItem()
    {
        var selectedClips = Selection.objects
            .Select(obj => AssetDatabase.GetAssetPath(obj))
            .Where(path => !string.IsNullOrEmpty(path))
            .Select(path => AssetDatabase.LoadAssetAtPath<AnimationClip>(path))
            .Where(clip => clip != null)
            .ToArray();

        if (selectedClips.Length == 0)
        {
            EditorUtility.DisplayDialog("Add to Animator", "Please select one or more animation clips (.anim).", "OK");
            return;
        }

        var controllerGuids = AssetDatabase.FindAssets("t:AnimatorController");
        if (controllerGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Add to Animator", "No animator controllers were found in the project.", "OK");
            return;
        }

        var controllerPaths = controllerGuids
            .Select(AssetDatabase.GUIDToAssetPath)
            .ToArray();

        AddToAnimatorWindow.ShowWindow(selectedClips, controllerPaths);
    }

    [MenuItem(MenuPath, true)]
    private static bool AddToAnimatorValidate()
    {
        foreach (var obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path))
                continue;

            if (Path.GetExtension(path).Equals(".anim", StringComparison.OrdinalIgnoreCase))
                return true;

            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null)
                return true;
        }

        return false;
    }

    private static void AddClipsToController(string controllerPath, AnimationClip[] clips)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("Add to Animator", $"Could not load animator controller at {controllerPath}.", "OK");
            return;
        }

        var stateMachine = controller.layers[0].stateMachine;
        int addedCount = 0;

        foreach (var clip in clips)
        {
            if (clip == null)
                continue;

            string stateName = GetUniqueStateName(stateMachine, clip.name);
            var state = stateMachine.AddState(stateName);
            state.motion = clip;
            addedCount++;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Add to Animator", $"Added {addedCount} animation(s) to \"{controller.name}\".", "OK");
    }

    private static string GetUniqueStateName(AnimatorStateMachine stateMachine, string baseName)
    {
        string name = string.IsNullOrEmpty(baseName) ? "Animation" : baseName;
        if (!stateMachine.states.Any(s => s.state.name == name))
            return name;

        int index = 1;
        while (stateMachine.states.Any(s => s.state.name == $"{name}_{index}"))
            index++;

        return $"{name}_{index}";
    }

    private class AddToAnimatorWindow : EditorWindow
    {
        private AnimationClip[] _clips;
        private string[] _controllerPaths;
        private int _selectedIndex;
        private Vector2 _scroll;

        public static void ShowWindow(AnimationClip[] clips, string[] controllerPaths)
        {
            var window = GetWindow<AddToAnimatorWindow>(true, "Add to Animator", true);
            window._clips = clips;
            window._controllerPaths = controllerPaths;
            window._selectedIndex = 0;
            window.minSize = new Vector2(360, 320);
            window.Show();
        }

        private void OnGUI()
        {
            if (_clips == null || _controllerPaths == null)
            {
                Close();
                return;
            }

            EditorGUILayout.LabelField("Selected animation clips:", EditorStyles.boldLabel);
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(100));
            foreach (var clip in _clips)
                EditorGUILayout.LabelField(clip.name);
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Choose an Animator Controller:", EditorStyles.boldLabel);

            _selectedIndex = GUILayout.SelectionGrid(
                _selectedIndex,
                _controllerPaths,
                1,
                EditorStyles.radioButton
            );

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel"))
            {
                Close();
                return;
            }

            if (GUILayout.Button("Add To Controller"))
            {
                AddClipsToController(_controllerPaths[_selectedIndex], _clips);
                Close();
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
