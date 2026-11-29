using System.Collections.Generic;
using System.Linq;
using ProyectoAR.Game;
using ProyectoAR.Hands;
using ProyectoAR.Room;
using ProyectoAR.Settings;
using ProyectoAR.Spells;
using ProyectoAR.Targets;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Gestures;

namespace ProyectoAR.Editor
{
    /// <summary>
    /// Generates the main scene and the assets it needs (materials, prefabs, spells) from code,
    /// so the scene can be rebuilt reproducibly after pulling changes:
    /// menu <c>ProyectoAR &gt; Generar escena principal</c>.
    /// Re-running it updates the generated assets in place (same GUIDs) and recreates the scene.
    /// </summary>
    public static class MainSceneBuilder
    {
        const string k_ProjectRoot = "Assets/_Project";
        const string k_GeneratedRoot = k_ProjectRoot + "/Generated";
        const string k_MaterialsFolder = k_GeneratedRoot + "/Materials";
        const string k_PrefabsFolder = k_GeneratedRoot + "/Prefabs";
        const string k_SpellsFolder = k_GeneratedRoot + "/Spells";
        const string k_ScenesFolder = k_ProjectRoot + "/Scenes";
        const string k_ScenePath = k_ScenesFolder + "/Main.unity";

        const string k_HandsRigPath =
            "Assets/Samples/XR Interaction Toolkit/3.5.1/Hands Interaction Demo/Prefabs/XR Origin Hands (XR Rig).prefab";
        const string k_HandShapesFolder = "Assets/Samples/XR Hands/1.8.1/Gestures/Examples/Hand Shapes";
        const string k_FistShapePath = k_HandShapesFolder + "/Fist Hand Shape.asset";
        const string k_PointShapePath = k_HandShapesFolder + "/Point Hand Shape.asset";

        const string k_UnlitShader = "Universal Render Pipeline/Unlit";
        const string k_OcclusionShader = "ProyectoAR/OcclusionDepthOnly";
        const string k_RoomDebugShader = "ProyectoAR/RoomMeshDebug";

        [MenuItem("ProyectoAR/Generar escena principal")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_HandsRigPath);
            var fistShape = AssetDatabase.LoadAssetAtPath<XRHandShape>(k_FistShapePath);
            var pointShape = AssetDatabase.LoadAssetAtPath<XRHandShape>(k_PointShapePath);
            var missing = new List<string>();
            if (rigPrefab == null) missing.Add(k_HandsRigPath);
            if (fistShape == null) missing.Add(k_FistShapePath);
            if (pointShape == null) missing.Add(k_PointShapePath);
            foreach (var shader in new[] { k_UnlitShader, k_OcclusionShader, k_RoomDebugShader })
            {
                if (Shader.Find(shader) == null)
                    missing.Add($"shader '{shader}'");
            }

            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("ProyectoAR",
                    "No se puede generar la escena. Falta:\n\n" + string.Join("\n", missing) +
                    "\n\n¿Están importados los samples de XR Interaction Toolkit (Hands Interaction Demo) y XR Hands (Gestures)?",
                    "OK");
                return;
            }

            foreach (var folder in new[] { k_MaterialsFolder, k_PrefabsFolder, k_SpellsFolder, k_ScenesFolder })
                EnsureFolder(folder);

            var assets = CreateAssets();
            BuildScene(rigPrefab, fistShape, pointShape, assets);

            AssetDatabase.SaveAssets();
            Debug.Log($"[ProyectoAR] Escena generada en {k_ScenePath}");
        }

        sealed class GeneratedAssets
        {
            public Material RoomOcclusion;
            public Material RoomVisible;
            public MeshFilter RoomMeshChunk;
            public Target Target;
            public SpellDefinition Fireball;
            public SpellDefinition Orb;
        }

        static GeneratedAssets CreateAssets()
        {
            var assets = new GeneratedAssets
            {
                RoomOcclusion = CreateOrUpdateMaterial("RoomOcclusion", k_OcclusionShader, null),
                RoomVisible = CreateOrUpdateMaterial("RoomMeshVisible", k_RoomDebugShader, new Color(0.2f, 0.8f, 1f, 0.35f)),
            };
            var fireballMaterial = CreateOrUpdateMaterial("Fireball", k_UnlitShader, new Color(1f, 0.45f, 0.05f));
            var orbMaterial = CreateOrUpdateMaterial("Orb", k_UnlitShader, new Color(0.3f, 0.9f, 1f));
            var targetMaterial = CreateOrUpdateMaterial("Target", k_UnlitShader, new Color(0.9f, 0.1f, 0.15f));
            var targetCenterMaterial = CreateOrUpdateMaterial("TargetCenter", k_UnlitShader, Color.white);

            // Room mesh chunk instantiated by ARMeshManager for every mesh it receives.
            var chunk = new GameObject("RoomMeshChunk");
            chunk.AddComponent<MeshFilter>();
            chunk.AddComponent<MeshRenderer>().sharedMaterial = assets.RoomOcclusion;
            chunk.AddComponent<MeshCollider>();
            assets.RoomMeshChunk = SavePrefab(chunk, "RoomMeshChunk").GetComponent<MeshFilter>();

            var fireball = SavePrefab(CreateProjectile("Fireball", 0.12f, 0.4f, fireballMaterial), "Fireball");
            var orb = SavePrefab(CreateProjectile("Orb", 0.08f, 0.15f, orbMaterial), "Orb");
            assets.Target = SavePrefab(CreateTarget(targetMaterial, targetCenterMaterial), "Target").GetComponent<Target>();

            assets.Fireball = CreateOrLoad<SpellDefinition>(k_SpellsFolder + "/Fireball.asset");
            assets.Fireball.ProjectilePrefab = fireball.GetComponent<Projectile>();
            assets.Fireball.CastMode = CastMode.HoldAndThrow;
            assets.Fireball.ThrowVelocityScale = 1.8f;
            assets.Fireball.Lifetime = 6f;
            assets.Fireball.UseSettingsBounciness = false;
            assets.Fireball.BaseBounciness = 0.15f;
            assets.Fireball.Cooldown = 0.5f;
            EditorUtility.SetDirty(assets.Fireball);

            assets.Orb = CreateOrLoad<SpellDefinition>(k_SpellsFolder + "/Orb.asset");
            assets.Orb.ProjectilePrefab = orb.GetComponent<Projectile>();
            assets.Orb.CastMode = CastMode.Shoot;
            assets.Orb.ShootSpeed = 4f;
            assets.Orb.Lifetime = 8f;
            assets.Orb.UseSettingsBounciness = true;
            assets.Orb.Cooldown = 0.4f;
            EditorUtility.SetDirty(assets.Orb);

            return assets;
        }

        static GameObject CreateProjectile(string name, float diameter, float mass, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            go.AddComponent<Projectile>();
            return go;
        }

        static GameObject CreateTarget(Material ringMaterial, Material centerMaterial)
        {
            // A flat disc whose local up axis is the surface normal.
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Target";
            go.transform.localScale = new Vector3(0.3f, 0.015f, 0.3f);
            go.GetComponent<MeshRenderer>().sharedMaterial = ringMaterial;

            // The primitive's capsule collider becomes a sphere on such a flat scale; use a box instead,
            // thicker than the disc so fast projectiles still register a hit.
            Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 8f, 1f);

            var center = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            center.name = "Center";
            Object.DestroyImmediate(center.GetComponent<CapsuleCollider>());
            center.transform.SetParent(go.transform, false);
            center.transform.localScale = new Vector3(0.4f, 1.2f, 0.4f);
            center.GetComponent<MeshRenderer>().sharedMaterial = centerMaterial;

            go.AddComponent<Target>();
            return go;
        }

        static void BuildScene(GameObject rigPrefab, XRHandShape fistShape, XRHandShape pointShape, GeneratedAssets assets)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light for the (lit) hand visuals of the rig; gameplay materials are unlit.
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // AR session.
            var session = new GameObject("AR Session");
            session.AddComponent<ARSession>();
            session.AddComponent<ARInputManager>();

            // XR rig with hand tracking (from the XRI Hands Interaction Demo sample).
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
            var origin = rig.GetComponent<XROrigin>();
            var camera = origin.Camera;

            // Passthrough: AR Camera Manager + transparent background (Unity OpenXR: Meta docs, "Scene setup").
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            if (!camera.TryGetComponent<ARCameraManager>(out _))
                camera.gameObject.AddComponent<ARCameraManager>();

            // Planes: ARPlaneManager must sit on the XR Origin. Disabled until the scene permission is granted.
            var planeManager = rig.AddComponent<ARPlaneManager>();
            planeManager.enabled = false;

            // Room mesh: ARMeshManager must be a child of the XR Origin; its scale is the meshing volume.
            var meshGo = new GameObject("Room Mesh");
            meshGo.transform.SetParent(rig.transform, false);
            meshGo.transform.localScale = Vector3.one * 10f;
            var meshManager = meshGo.AddComponent<ARMeshManager>();
            meshManager.meshPrefab = assets.RoomMeshChunk;
            meshManager.enabled = false;

            var permission = new GameObject("Scene Permission").AddComponent<ScenePermissionGate>();
            permission.EnableOnGranted = new Behaviour[] { planeManager, meshManager };

            // Game systems.
            var game = new GameObject("Game");
            var settings = game.AddComponent<SettingsHub>();
            game.AddComponent<GravityApplier>().SettingsHub = settings;

            var room = new GameObject("Room");
            var surfaces = room.AddComponent<RoomSurfaces>();
            surfaces.PlaneManager = planeManager;
            var visibility = room.AddComponent<RoomMeshVisibility>();
            visibility.MeshManager = meshManager;
            visibility.SettingsHub = settings;
            visibility.OcclusionMaterial = assets.RoomOcclusion;
            visibility.VisibleMaterial = assets.RoomVisible;

            var spawner = game.AddComponent<TargetSpawner>();
            spawner.TargetPrefab = assets.Target;
            spawner.RoomSurfaces = surfaces;
            spawner.SettingsHub = settings;
            spawner.Head = camera.transform;

            // Gestures + spells for both hands.
            foreach (var handedness in new[] { Handedness.Left, Handedness.Right })
            {
                var hand = new GameObject($"{handedness} Hand Spells");
                hand.transform.SetParent(game.transform, false);
                var events = hand.AddComponent<XRHandTrackingEvents>();
                events.handedness = handedness;

                AddSpell(hand, events, origin, fistShape, assets.Fireball, settings);
                AddSpell(hand, events, origin, pointShape, assets.Orb, settings);
            }

            // Score board.
            var boardGo = new GameObject("Score Board");
            var text = boardGo.AddComponent<TextMeshPro>();
            text.text = "Puntos: 0";
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.01f;
            text.fontSizeMax = 10f;
            text.rectTransform.sizeDelta = new Vector2(0.6f, 0.12f);
            var board = boardGo.AddComponent<ScoreBoard>();
            board.Spawner = spawner;
            board.Text = text;
            board.Head = camera.transform;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, k_ScenePath);
            SetAsFirstBuildScene(k_ScenePath);
        }

        static void AddSpell(GameObject hand, XRHandTrackingEvents events, XROrigin origin, XRHandShape shape,
            SpellDefinition spell, SettingsHub settings)
        {
            var detector = hand.AddComponent<HandGestureDetector>();
            detector.HandTrackingEvents = events;
            detector.Origin = origin;
            detector.HandShapeOrPose = shape;

            var caster = hand.AddComponent<SpellCaster>();
            caster.Gesture = detector;
            caster.Spell = spell;
            caster.SettingsHub = settings;
        }

        static void SetAsFirstBuildScene(string path)
        {
            var others = EditorBuildSettings.scenes.Where(s => s.path != path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) }.Concat(others).ToArray();
        }

        static Material CreateOrUpdateMaterial(string name, string shaderName, Color? color)
        {
            var path = $"{k_MaterialsFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            if (color.HasValue && material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color.Value);
            EditorUtility.SetDirty(material);
            return material;
        }

        static T CreateOrLoad<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // Saves (or overwrites, keeping the GUID) a prefab and destroys the temporary scene object.
        static GameObject SavePrefab(GameObject instance, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{k_PrefabsFolder}/{name}.prefab");
            Object.DestroyImmediate(instance);
            return prefab;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
