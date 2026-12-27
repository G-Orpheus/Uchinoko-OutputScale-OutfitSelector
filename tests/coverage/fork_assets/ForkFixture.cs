// Runs only in a disposable copy of a fork test project.
// Build a real humanoid prefab from our FBX and the MA accessory prefab.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using nadena.dev.modular_avatar.core;

public static class ForkFixture
{
    public static void Build()
    {
        string scenario = File.ReadAllText("scenario.txt").Trim();
        string name = scenario == "Posed" || scenario == "Plugin" ? scenario : "Pilot";
        string model = "Assets/Pilot.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.SaveAndReimport();
        var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
        root.name = name;
        var nodes = root.GetComponentsInChildren<Transform>();
        var desc = new HumanDescription {
            human = HumanTrait.BoneName.Select(h => new HumanBone {
                humanName = h, boneName = h.Replace(" ", ""),
                limit = new HumanLimit {useDefaultValues = true}
            }).Where(h => nodes.Any(n => n.name == h.boneName)).ToArray(),
            skeleton = nodes.Select(n => new SkeletonBone {
                name = n.name, position = n.localPosition, rotation = n.localRotation, scale = n.localScale
            }).ToArray(),
            upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
            armStretch = .05f, legStretch = .05f
        };
        var avatar = AvatarBuilder.BuildHumanAvatar(root, desc);
        if (!avatar.isValid || !avatar.isHuman) throw new InvalidOperationException("Humanoid build failed");
        AssetDatabase.CreateAsset(avatar, "Assets/ForkAvatar.asset");
        // Unity can return a missing component wrapper that only compares equal to null.
        var animator = root.GetComponent<Animator>();
        if (!animator) animator = root.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.Rebind();
        // In this SDK-free project NDMF needs an explicit avatar root for MA Bone Proxy.
        root.AddComponent<nadena.dev.ndmf.runtime.components.NDMFAvatarRoot>();
        var hat = UnityEngine.Object.Instantiate(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/" + name + ".prefab"), root.transform);
        hat.name = "ForkHat";
        var proxy = hat.GetComponent<ModularAvatarBoneProxy>();
        proxy.target = animator.GetBoneTransform(HumanBodyBones.Head);
        if (!proxy.target || proxy.target == hat.transform.parent) throw new Exception("Invalid proxy control");
        // AsChildKeepPosition retains world space. The fixture stores a
        // head-relative height, so place it above the head before baking.
        hat.transform.position = proxy.target.position + hat.transform.localPosition;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var label = r == hat.GetComponent<Renderer>() ? "Ribbon" : r.name;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/" + label + ".png");
            if (!tex) throw new Exception("Missing texture for " + label);
            var mat = new Material(Shader.Find("Standard")) {name = "Fork" + r.name, mainTexture = tex};
            AssetDatabase.CreateAsset(mat, "Assets/" + r.name + ".mat");
            r.sharedMaterial = mat;
        }
        if (scenario == "Posed")
            animator.GetBoneTransform(HumanBodyBones.RightLowerArm).localPosition += Vector3.up * .025f;
        if (scenario == "Plugin") root.AddComponent<ForkForeignTag>();
        string path = "Assets/Generated/" + name + ".prefab";
        AssetDatabase.CreateFolder("Assets", "Generated");
        if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new Exception("Failed to create " + path);
        AssetDatabase.SaveAssets();
        Debug.Log("FORK_READY " + scenario);
    }
}
