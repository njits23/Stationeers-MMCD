using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Objects;
using HarmonyLib;
using LaunchPadBooster;
using modularconsolemod;
using UnityEngine;

namespace MoreModularConsoleDevices
{
    /// <summary>Entry point; StationeersLaunchPad calls OnLoaded.</summary>
    public class MoreModularConsoleDevicesMod : MonoBehaviour
    {
        public void OnLoaded(List<GameObject> prefabs)
        {
            var mod = new Mod("MoreModularConsoleDevices", "1.3.0");
            mod.Networking.Required = true;
            new Harmony("MoreModularConsoleDevices").PatchAll(typeof(MoreModularConsoleDevicesMod).Assembly);
        }
    }

    /// <summary>
    /// Makes the new prefabs out of ModularConsolesReloaded's before the game registers them. Has to run after that mod's
    /// own prefix on the same method, which adds its prefabs and sets their materials and tools.
    /// </summary>
    [HarmonyPatch(typeof(Prefab), nameof(Prefab.LoadAll))]
    public static class PrefabMaker
    {
        const string UtilityName = "ModularDeviceUtilityButton2x2";
        const string SquareName = "ModularDeviceSquareButton";
        const string FlipCoverName = "ModularDeviceFlipCoverButton";
        const string InputsKit = "ItemKitModularConsoleInputs", DisplaysKit = "ItemKitModularConsoleDisplays";
        static readonly InteractableType[] States = { InteractableType.Color, InteractableType.OnOff, InteractableType.Powered };
        static Transform _holder;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter("ModularConsoleReloaded")]
        public static void Prefix()
        {
            Add("ModularDeviceUtilityButtonColor2x2", UtilityName, InputsKit, UtilityButtonColor);
            Add("ModularDeviceFlipCoverButton2x2", FlipCoverName, InputsKit, FlipCoverButton2x2);
            foreach (var size in new[] { "2x2", "3x3" })
                Add("ModularDeviceSegmentedGauge" + size, "ModularDeviceGauge" + size, DisplaysKit, name => SegmentedGauge(name, "ModularDeviceGauge" + size));
        }

        /// <summary>Makes one prefab and puts it in a kit, right after the prefab it is made from.</summary>
        static void Add(string name, string after, string kitName, Func<string, Structure> make)
        {
            try
            {
                if (WorldManager.Instance.SourcePrefabs.Any(p => p != null && p.PrefabName == name)) return;
                var button = make(name);
                var kit = Find<Assets.Scripts.Objects.MultiConstructor>(kitName).Constructables;
                WorldManager.Instance.SourcePrefabs.Add(button);
                kit.Insert(kit.FindIndex(s => s != null && s.PrefabName == after) + 1, button);
                Debug.Log($"[MoreModularConsoleDevices] added {name} to {kitName}");
            }
            catch (Exception e)
            {
                Debug.LogError("[MoreModularConsoleDevices] could not add " + name);
                Debug.LogException(e);
            }
        }

        static T Find<T>(string name) where T : Thing =>
            WorldManager.Instance.SourcePrefabs.Find(p => p != null && p.PrefabName == name) as T
            ?? throw new InvalidOperationException($"prefab {name} not found; is ModularConsolesReloaded loaded and up to date?");

        // ---- Utility Button with the Color, On and Power states of the Logic Button Square ----

        static Structure UtilityButtonColor(string name)
        {
            var square = Find<StructureConsoleButton>(SquareName);
            var button = Copy<StructureConsoleUtilityButton, StructureConsoleUtilityButtonColor>(Find<StructureConsoleUtilityButton>(UtilityName), name);
            button.UsedPower = square.UsedPower;
            button.emissiveRenderer = button.MeshRenderer;
            foreach (var state in States)
                button.Interactables.Add(CopyState(square.Interactables.First(i => i.Action == state), button));
            return button;
        }

        // ---- Flip Cover Button enlarged to 2 x 2 cells, with a label ----

        // The frame gets the width of the Utility Button's (12.15 cm); the depth grows less, so it doesn't stick out so far.
        static readonly Vector3 Scale = new Vector3(2.06f, 2.06f, 1.3f);
        // The original is centred on its own cell at x = 1 mm; 2 x 2 cells have their centre half a cell (3.125 cm) further on.
        static readonly Vector3 Offset = new Vector3(0.03125f - 0.001f * Scale.x, 0.03125f, 0f);
        const float FaceTop = 0.0236f + 0.0074f;   // of the original's button mesh
        const float LabelSize = 0.066f, LabelGap = 0.0004f;

        static Vector3 Enlarge(Vector3 p) => Vector3.Scale(p, Scale) + Offset;

        static Structure FlipCoverButton2x2(string name)
        {
            var utility = Find<StructureConsoleUtilityButton>(UtilityName);
            var button = Copy<StructureConsoleButton, StructureConsoleFlipCoverButtonLabeled>(Find<StructureConsoleButton>(FlipCoverName), name);
            var root = button.transform;
            var face = root.Find("SmallButton") ?? throw new InvalidOperationException("no SmallButton in " + FlipCoverName);
            var cover = root.Find("Cover") ?? throw new InvalidOperationException("no Cover in " + FlipCoverName);
            var press = root.Find("ActivateCollider") ?? throw new InvalidOperationException("no ActivateCollider in " + FlipCoverName);

            // The root can't be scaled (the board places it by its origin) and the animation sets SmallButton's position,
            // so those two meshes move to an enlarged child. Of the cover the animation only sets the rotation.
            button.BuildStates[0].Visualizer = MoveMesh(root, "Frame");
            button.emissiveRenderer = button.paintableRenderer = MoveMesh(face, "Face");
            cover.localPosition = Enlarge(cover.localPosition);
            cover.localScale = Scale;
            EnlargeBox(root);
            EnlargeBox(press);

            button.labelRenderer = MakeLabel(face, utility.MeshRenderer.sharedMaterials[utility.materialLabelIndex]);
            button.Blueprint = EnlargeBlueprint(button.Blueprint, name);
            foreach (var i in button.Interactables)
                if (i.Collider is BoxCollider box) i.Bounds = new Bounds(box.center, box.size);
            return button;
        }

        /// <summary>The hologram shown while building: an outline mesh plus edge lines, which the game draws from the root's place and turn only.</summary>
        static GameObject EnlargeBlueprint(GameObject source, string name)
        {
            var copy = UnityEngine.Object.Instantiate(source, _holder);
            copy.name = name + "Blueprint";
            var wire = copy.GetComponent<Assets.Scripts.UI.Wireframe>();
            var outline = MoveMesh(copy.transform, "Outline");   // the game puts the root itself at 0,0,0
            wire.BlueprintRenderer = outline;
            wire.BlueprintMeshFilter = outline.GetComponent<MeshFilter>();
            wire.BlueprintBounds = new Bounds(wire.BlueprintBounds.center, Vector3.Scale(wire.BlueprintBounds.size, Scale));
            var lines = new Bounds(Enlarge(wire.WireframeEdges[0].Point1), Vector3.zero);
            foreach (var edge in wire.WireframeEdges)
            {
                lines.Encapsulate(edge.Point1 = Enlarge(edge.Point1));
                lines.Encapsulate(edge.Point2 = Enlarge(edge.Point2));
            }
            var mesh = wire.BlueprintMeshFilter.sharedMesh.bounds;
            Debug.Log($"[MoreModularConsoleDevices] hologram of {name}: outline {Enlarge(mesh.min):F4} to {Enlarge(mesh.max):F4}, lines {lines.min:F4} to {lines.max:F4}");
            return copy;
        }

        static MeshRenderer MoveMesh(Transform from, string childName)
        {
            var filter = from.GetComponent<MeshFilter>();
            var renderer = from.GetComponent<MeshRenderer>();
            var child = Child(from, childName);
            child.localPosition = Offset;
            child.localScale = Scale;
            child.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var moved = child.gameObject.AddComponent<MeshRenderer>();
            moved.sharedMaterials = renderer.sharedMaterials;
            UnityEngine.Object.DestroyImmediate(renderer);
            UnityEngine.Object.DestroyImmediate(filter);
            return moved;
        }

        static void EnlargeBox(Transform t)   // both have scale 1 and no rotation
        {
            var box = t.GetComponent<BoxCollider>();
            box.center = Enlarge(t.localPosition + box.center) - t.localPosition;
            box.size = Vector3.Scale(box.size, Scale);
        }

        static MeshRenderer MakeLabel(Transform face, Material material)
        {
            // Seen from the front (looking along -z, y up) the text runs towards -x.
            const float h = LabelSize / 2;
            var mesh = new Mesh
            {
                name = "FlipCoverButtonLabel",
                vertices = new[] { new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0), new Vector3(-h, -h, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            var label = Child(face, "Label");
            label.localPosition = new Vector3(0.03125f, 0.03125f, FaceTop * Scale.z + LabelGap);
            label.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = label.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        // ---- Gauges with a colour band in segments ----

        static Structure SegmentedGauge(string name, string source)
        {
            var gauge = Copy<StructureConsoleGauge, StructureConsoleSegmentedGauge>(Find<StructureConsoleGauge>(source), name);
            var segments = Child(gauge.emissiveRenderer.transform, "Segments");
            segments.gameObject.AddComponent<MeshFilter>();
            gauge.segmentRenderer = segments.gameObject.AddComponent<MeshRenderer>();
            gauge.segmentRenderer.sharedMaterials = new Material[0];
            return gauge;
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ---- copying ----

        /// <summary>Copy of a prefab under a new name, with its class replaced by a subclass.</summary>
        static TNew Copy<TOld, TNew>(TOld source, string name) where TOld : Thing where TNew : TOld
        {
            if (_holder == null)
            {
                // An inactive parent keeps Awake from running on the prefabs.
                var holder = new GameObject("~MoreModularConsoleDevices");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                _holder = holder.transform;
            }
            var go = UnityEngine.Object.Instantiate(source.gameObject, _holder);
            go.name = name;
            var old = go.GetComponent<TOld>();
            var copy = go.AddComponent<TNew>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var t = typeof(TOld); t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(flags))
                    f.SetValue(copy, f.GetValue(old));
            UnityEngine.Object.DestroyImmediate(old);

            copy.PrefabName = name;
            copy.PrefabHash = Animator.StringToHash(name);
            foreach (var i in copy.Interactables)
            {
                i.Parent = copy;
                foreach (var a in i.AssociatedAudioEvents) a.Parent = copy;
            }
            foreach (var a in copy.AudioEvents) a.Parent = copy;
            return copy;
        }

        static Interactable CopyState(Interactable source, Thing parent)
        {
            var copy = (Interactable)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(source, null);
            copy.Parent = parent;
            copy.Animator = parent.BaseAnimator;
            copy.AssociatedAudioEvents = new List<Assets.Scripts.Sound.GameAudioEvent>();
            return copy;
        }
    }
}
