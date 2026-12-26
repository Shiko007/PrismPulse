using System;
using System.Collections.Generic;
using System.IO;
using PrismPulse.Core.Light;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PrismPulse.Board.Editor
{
    /// <summary>
    /// Creates or updates every material, theme and prefab of the board, taking models from Art/Models. Run it again
    /// after models change. Values here are the source of truth.
    /// </summary>
    public static class BoardSetup
    {
        private const string Root = "Assets/_Game/Board";
        private const string Models = "Assets/_Game/Art/Models";
        public const string RigPath = Root + "/Prefabs/BoardRig.prefab";

        [MenuItem("Prism Pulse/Build Board Assets")]
        public static void Build()
        {
            foreach (var folder in new[] { "Materials", "Prefabs", "Prefabs/Pieces", "Prefabs/Mounts", "Prefabs/Ground", "Prefabs/Monuments", "Placeholder", "Rendering", "Data" })
                Folder($"{Root}/{folder}");

            var library = Asset<PieceLibrary>($"{Root}/Data/PieceLibrary.asset");
            library.Themes = Asset<ThemeLibrary>($"{Root}/Data/ThemeLibrary.asset");
            library.Themes.Themes = Themes();
            EditorUtility.SetDirty(library.Themes);
            Materials(library);

            var kinds = (PieceKind[])Enum.GetValues(typeof(PieceKind));
            var entries = new List<PieceLibrary.Entry>();
            foreach (var kind in kinds)
            {
                if (kind == PieceKind.Empty) continue;
                var parts = Parts($"{Models}/Pieces/{kind}.fbx", () => PlaceholderMeshes.Piece(kind), kind.ToString());
                entries.Add(new PieceLibrary.Entry { Kind = kind, Prefab = Prefab(library, "Pieces", kind.ToString(), parts, Slots.Piece) });
            }
            library.Pieces = entries.ToArray();
            library.MountTurn = Mount(library, "MountTurn");
            library.MountFixed = Mount(library, "MountFixed");
            library.MountCarry = Mount(library, "MountCarry");
            library.MountCarryTurn = Mount(library, "MountCarryTurn");
            library.Tile = Ground(library, "Tile", Slots.Tile);
            library.Socket = Ground(library, "Socket", Slots.Socket);
            library.Edge = Ground(library, "Edge", Slots.Rim);
            library.Corner = Ground(library, "Corner", Slots.Rim);
            library.Monuments = new GameObject[10];
            for (int i = 0; i < 10; i++)
            {
                string name = $"Monument{i + 1:00}";
                library.Monuments[i] = Prefab(library, "Monuments", name, MonumentParts($"{Models}/Monuments/{name}.fbx"), Slots.Monument);
            }
            EditorUtility.SetDirty(library);
            Rig(library, Profile());
            AssetDatabase.SaveAssets();
            Debug.Log("Board assets built");
        }

        // ---------------------------------------------------------------- materials

        private static void Materials(PieceLibrary l)
        {
            l.Frame = Mat("Frame", "Frame", ("_Base", new Vector4(0.050f, 0.056f, 0.082f, 1)), ("_Reflect", 0.85f), ("_Catch", 0.9f));
            l.Mirror = Mat("Mirror", "Frame", ("_Base", new Vector4(0.42f, 0.47f, 0.56f, 1)), ("_Reflect", 1.1f), ("_Catch", 0.8f));
            l.Rim = Mat("Rim", "Frame", ("_Base", new Vector4(0.03f, 0.035f, 0.06f, 1)), ("_Reflect", 0.7f), ("_Catch", 0.8f));
            l.Stone = Mat("Stone", "Slate", ("_Base", new Vector4(0.055f, 0.058f, 0.080f, 1)), ("_Checker", 0f), ("_Receive", 0.8f));
            l.Slate = Mat("Slate", "Slate", ("_Base", new Vector4(0.02f, 0.024f, 0.045f, 1)), ("_Checker", 0.09f), ("_Receive", 1f));
            l.Glass = Mat("Glass", "Glass", ("_Tint", new Vector4(0.55f, 0.72f, 1f, 0.16f)));
            l.Glow = Mat("Glow", "Glow", ("_Color", new Vector4(0.02f, 0.024f, 0.04f, 1)));
            l.SocketGlow = Mat("SocketGlow", "Glow", ("_Color", new Vector4(0.10f, 0.14f, 0.24f, 1)));
            l.Shard = Mat("Shard", "Shard");
            l.Beam = Mat("Beam", "Beam", ("_Speed", BeamLayer.Speed));
            l.Fx = Mat("Fx", "Fx");
            l.Ghost = Mat("Ghost", "Ghost");
        }

        private static Material Mat(string name, string shader, params (string, object)[] values)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var source = AssetDatabase.LoadAssetAtPath<Shader>($"{Root}/Shaders/{shader}.shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = source;
            foreach (var (key, value) in values)
            {
                if (value is Vector4 v) material.SetVector(key, v);
                else material.SetFloat(key, Convert.ToSingle(value));
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static ChapterTheme[] Themes() => new[]
        {
            Theme("Home", "0E1030", "05050F", "2A1F66", "0C2F4A", "2A2F4C", "232842", "8FA2E8", "5B7BFF", "FF7AD9"),
            Theme("First Light", "10122E", "06060F", "4A2A2E", "15225C", "2C2F4A", "272A42", "A5A8E0", "FF8A3D", "FFE08A"),
            Theme("Two Ways", "08182E", "03070F", "0E4560", "1B2466", "22344C", "1D2C42", "86B4E6", "2F8CFF", "7CF0FF"),
            Theme("Mixing", "1B0E33", "08040F", "57206A", "202070", "352B50", "2D2446", "B896EC", "FF4FA8", "7A6BFF"),
            Theme("Stained Glass", "250C20", "0B0409", "66222E", "3A1A5C", "3F2A40", "372438", "E29AB8", "FF4A5E", "FFC24A"),
            Theme("Carry", "0C1C24", "04090C", "1C4A4C", "1E2C54", "2A3A46", "24323E", "93C2CC", "38D6B4", "B6F27A"),
            Theme("Spectrum", "0B0B16", "030307", "33205E", "0F3B4C", "26283A", "212333", "A6ACCC", "FF4F6A", "4FA0FF"),
            Theme("Colour Mirrors", "06201F", "020B0B", "0B5A52", "3A2160", "203B40", "1B3338", "82D0C4", "20E0C0", "D06BFF"),
            Theme("Bent Light", "071A3A", "02060F", "10508A", "10275C", "20334F", "1B2C46", "80B0F2", "2F6BFF", "9FF0FF"),
            Theme("Light Guides", "0F1D14", "040A06", "2C5024", "0E3F48", "2B3A35", "25332F", "A2CCA8", "4BE06B", "F2F08A"),
            Theme("Aurora", "081826", "03050C", "0F5A46", "4A1F6E", "253449", "202D40", "90C6D8", "3CF0A0", "B45CFF")
        };

        private static ChapterTheme Theme(string name, params string[] c)
        {
            Color C(int i) { ColorUtility.TryParseHtmlString("#" + c[i], out var color); return color; }
            return new ChapterTheme
            {
                Name = name, Top = C(0), Bottom = C(1), GlowA = C(2), GlowB = C(3), Slate = C(4), Rim = C(5), Studio = C(6), MonumentLow = C(7), MonumentHigh = C(8)
            };
        }

        // ---------------------------------------------------------------- models

        private enum Slots { Piece, Tile, Socket, Rim, Monument }

        private struct Part
        {
            public string Name;
            public Mesh Mesh;
            public string[] Slots;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
        }

        private static GameObject Mount(PieceLibrary l, string name) =>
            Prefab(l, "Mounts", name, Parts($"{Models}/Mounts/{name}.fbx", () => PlaceholderMeshes.Mount(name), name), Slots.Piece);

        private static GameObject Ground(PieceLibrary l, string name, Slots slots) =>
            Prefab(l, "Ground", name, Parts($"{Models}/Board/{name}.fbx", () => PlaceholderMeshes.Board(name), name), slots);

        private static List<Part> Parts(string fbx, Func<PlaceholderMeshes.Shape> fallback, string name)
        {
            var parts = FromModel(fbx);
            if (parts.Count > 0) return parts;
            parts.Add(Placeholder(fallback(), name));
            return parts;
        }

        private static List<Part> MonumentParts(string fbx)
        {
            var parts = FromModel(fbx);
            if (parts.Count > 0) return parts;
            for (int i = 0; i <= 12; i++) parts.Add(Placeholder(PlaceholderMeshes.MonumentPart(i), i == 0 ? "Base" : $"Shard_{i:00}"));
            return parts;
        }

        private static Part Placeholder(PlaceholderMeshes.Shape shape, string name) => new Part
        {
            Name = name, Mesh = PlaceholderMeshes.Save(shape, name, $"{Root}/Placeholder"), Slots = shape.Slots, Scale = Vector3.one, Rotation = Quaternion.identity
        };

        private static List<Part> FromModel(string fbx)
        {
            var parts = new List<Part>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) return parts;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var m = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                var slots = new string[materials.Length];
                for (int i = 0; i < slots.Length; i++) slots[i] = materials[i] == null ? "Frame" : materials[i].name.Split('.', ' ')[0];
                parts.Add(new Part { Name = filter.name, Mesh = filter.sharedMesh, Slots = slots, Position = m.GetColumn(3), Rotation = m.rotation, Scale = m.lossyScale });
            }
            return parts;
        }

        private static GameObject Prefab(PieceLibrary l, string folder, string name, List<Part> parts, Slots slots)
        {
            var root = new GameObject(name);
            foreach (var part in parts)
            {
                var child = new GameObject(part.Name);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = part.Position;
                child.transform.localRotation = part.Rotation;
                child.transform.localScale = part.Scale;
                child.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                var materials = new Material[part.Slots.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = Slot(l, part.Slots[i], slots);
                Quiet(child.AddComponent<MeshRenderer>()).sharedMaterials = materials;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{folder}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material Slot(PieceLibrary l, string slot, Slots slots)
        {
            if (slots == Slots.Tile) return slot == "Frame" ? l.Rim : l.Slate;
            if (slots == Slots.Rim) return l.Rim;
            if (slots == Slots.Socket && slot == "Glow") return l.SocketGlow;
            if (slots == Slots.Socket && slot == "Stone") return l.Slate;
            if (slots == Slots.Monument && (slot == "Glass" || slot == "Glow")) return l.Shard;
            switch (slot)
            {
                case "Glass": return l.Glass;
                case "Glow": return l.Glow;
                case "Mirror": return l.Mirror;
                case "Stone": return l.Stone;
                default: return l.Frame;
            }
        }

        private static MeshRenderer Quiet(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        // ---------------------------------------------------------------- rig

        private static VolumeProfile Profile()
        {
            string path = $"{Root}/Rendering/BoardVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var bloom = Component<Bloom>(profile);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.58f);
            bloom.clamp.Override(8);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Half);
            bloom.maxIterations.Override(5);
            Component<Tonemapping>(profile).mode.Override(TonemappingMode.None);
            Component<Vignette>(profile).intensity.Override(0);
            Component<ChromaticAberration>(profile).intensity.Override(0);
            Component<FilmGrain>(profile).intensity.Override(0);
            Component<MotionBlur>(profile).intensity.Override(0);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var found)) return found;
            var made = profile.Add<T>();
            made.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(made, profile);
            return made;
        }

        private static void Rig(PieceLibrary library, VolumeProfile profile)
        {
            var root = new GameObject("BoardRig");
            var stage = root.AddComponent<BoardStage>();

            var cameraObject = Child(root, "Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 200;
            camera.fieldOfView = 26;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            cameraObject.transform.SetPositionAndRotation(new Vector3(0, 20, -8), Quaternion.Euler(68, 0, 0));
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;

            var background = Drawn(Child(cameraObject, "Background"), Fullscreen(), Mat("Background", "Background"));
            stage._camera = camera;
            stage._background = background;
            stage._themes = library.Themes;

            var boardObject = Child(root, "Board");
            var board = boardObject.AddComponent<BoardView>();
            board._stage = stage;
            board._library = library;
            board._beamRenderer = Drawn(Child(boardObject, "Beams"), null, library.Beam);
            board._fxRenderer = Drawn(Child(boardObject, "Fx"), null, library.Fx);

            var monument = Child(root, "Monument").AddComponent<MonumentView>();
            monument._stage = stage;
            monument._library = library;

            var volume = Child(root, "Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100;
            volume.sharedProfile = profile;

            var light = Child(root, "Key Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.8f, -0.4f));

            PrefabUtility.SaveAsPrefabAsset(root, RigPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static MeshRenderer Drawn(GameObject on, Mesh mesh, Material material)
        {
            on.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = Quiet(on.AddComponent<MeshRenderer>());
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static Mesh Fullscreen()
        {
            string path = $"{Root}/Rendering/Fullscreen.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 3, 0), new Vector3(3, -1, 0) }, triangles = new[] { 0, 1, 2 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 1000)
            };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
