#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed partial class HunterSchool
{
    const string SchoolScenePath = "Assets/Scenes/SampleScene.unity";
    const string SceneAssetsPath = "Assets/HunterSchool/SceneAssets";

    [MenuItem("Hunter School/Generate Editable Scene")]
    static void GenerateEditableSceneFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        GenerateEditableScene();
    }

    public static void GenerateEditableScene()
    {
        var scene = EditorSceneManager.OpenScene(SchoolScenePath);
        var school = Array.Find(scene.GetRootGameObjects(), root => root.GetComponent<HunterSchool>() != null)
            .GetComponent<HunterSchool>();
        if (school.stage != null) return;

        school.GenerateSchool();
        if (!AssetDatabase.IsValidFolder(SceneAssetsPath))
            AssetDatabase.CreateFolder("Assets/HunterSchool", "SceneAssets");

        var generatedRoots = new[] { school.stage, school.bow, school.reward };
        foreach (var root in generatedRoots)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                SaveGeneratedAsset(filter.sharedMesh, filter.name, "asset");

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                SaveGeneratedAsset(material.mainTexture, material.name, "asset");
                SaveGeneratedAsset(material, material.name, "mat");
            }
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the editable Hunter School scene.");

        Selection.activeGameObject = school.stage.gameObject;
        Debug.Log("Saved the editable Hunter School scene.");
    }

    static void SaveGeneratedAsset(UnityEngine.Object asset, string label, string extension)
    {
        if (asset == null || EditorUtility.IsPersistent(asset)) return;
        var path = AssetDatabase.GenerateUniqueAssetPath($"{SceneAssetsPath}/{label}.{extension}");
        AssetDatabase.CreateAsset(asset, path);
    }
}
#endif
