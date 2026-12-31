using System;
using System.Collections.Generic;
using Assets.Scripts;
using Assets.Scripts.Networking;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Motherboards;
using Assets.Scripts.Objects.Pipes;
using Assets.Scripts.Util;
using modularconsolemod;
using UnityEngine;

namespace MoreModularConsoleDevices
{
    /// <summary>
    /// Gauge whose colour band can be split into segments through its device memory. Addresses 0 to 8 hold one split each, packed the
    /// way the game packs its instructions: bits 0-7 the colour, bits 8-39 the value where it starts (start * 256 + colour).
    /// The part before the first split has the gauge's own Color.
    /// </summary>
    public class StructureConsoleSegmentedGauge : StructureConsoleGauge, IMemoryReadable, IMemoryWritable, ILogicStack
    {
        public const int Splits = 9;
        const ushort SplitsFlag = 512;   // network update flag; 1 to 256 are taken by the base classes

        // The original band: a flat ring in steps of 20 degrees that covers exactly the travel of the needle.
        // Seen from the front it runs clockwise, which is anticlockwise in the model's own x and y.
        const float StartAngle = -50f, Travel = 280f, Facet = 20f;
        const float Inner = 0.0238f, Outer = 0.0427f, Height = 0.0181f;
        const float LineWidth = 0.0012f, LineOverhang = 0.001f, LineHeight = Height + 0.0003f;

        // The game's colour textures are palette sheets; this is the point on them that the original band uses.
        static readonly Vector2 PalettePoint = new Vector2(0.8798828f, 0.8481445f);
        static readonly int DiffuseIndexId = Shader.PropertyToID("_DiffuseIndex");

        public MeshRenderer segmentRenderer;

        // Kept as one whole number per split: start (32 bits), colour (8 bits) and a 1 that marks it as set. The game saves and loads
        // this stack itself, but leaves out zeros; with the mark blue from 0, which is packed as 0, is kept as well.
        readonly LogicStack _splits = new LogicStack(Splits);
        const long SetMark = 1L << 40;

        static readonly Dictionary<int, Material> Materials = new Dictionary<int, Material>();
        MeshFilter _bandFilter;
        Mesh _band, _segments;
        volatile bool _changed = true;
        int _minimum, _maximum;

        // ---- memory ----

        public int GetStackSize() => Splits;

        public LogicStack GetLogicStack() => _splits;

        // An address outside 0 to 8 makes the stack itself throw, which stops the chip with an error.
        public double ReadMemory(int address) =>
            Get(address, out var start, out var color) ? LogicStack.PackInt32((byte)color, start) : double.NaN;

        public void WriteMemory(int address, double value)
        {
            // Chips refuse a typed nan as an operand, so infinity removes a split too.
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                Set(address, 0);
                return;
            }
            if (Math.Abs(value) >= SetMark) throw new StackOverflowException();
            var packed = (long)value;
            var start = packed >> 8;
            var color = (int)(packed & 0xFF);
            if (start != (int)start || !GameManager.IsLogicSelectableColor(color)) throw new StackOverflowException();
            Set(address, SetMark | ((long)color << 32) | (uint)(int)start);
        }

        public void ClearMemory()
        {
            for (var n = 0; n < Splits; n++) Set(n, 0);
        }

        bool Get(int split, out int value, out int color)
        {
            var packed = (long)_splits[split];
            value = (int)(uint)packed;
            color = (int)(packed >> 32) & 0xFF;
            return packed != 0;
        }

        void Set(int split, double packed)
        {
            if (_splits[split] == packed) return;
            _splits[split] = packed;
            _changed = true;
            if (NetworkManager.IsServer) NetworkUpdateFlags |= SplitsFlag;
        }

        // ---- saving and multiplayer ----

        public override void DeserializeSave(ThingSaveData baseData)
        {
            base.DeserializeSave(baseData);
            _changed = true;
        }

        public override void BuildUpdate(RocketBinaryWriter writer, ushort networkUpdateType)
        {
            base.BuildUpdate(writer, networkUpdateType);
            if (IsNetworkUpdateRequired(SplitsFlag, networkUpdateType)) WriteSplits(writer);
        }

        public override void ProcessUpdate(RocketBinaryReader reader, ushort networkUpdateType)
        {
            base.ProcessUpdate(reader, networkUpdateType);
            if (IsNetworkUpdateRequired(SplitsFlag, networkUpdateType)) ReadSplits(reader);
        }

        public override void SerializeOnJoin(RocketBinaryWriter writer)
        {
            base.SerializeOnJoin(writer);
            WriteSplits(writer);
        }

        public override void DeserializeOnJoin(RocketBinaryReader reader)
        {
            base.DeserializeOnJoin(reader);
            ReadSplits(reader);
        }

        void WriteSplits(RocketBinaryWriter writer)
        {
            for (var n = 0; n < Splits; n++) writer.WriteDouble(_splits[n]);
        }

        void ReadSplits(RocketBinaryReader reader)
        {
            for (var n = 0; n < Splits; n++) _splits[n] = reader.ReadDouble();
            _changed = true;
        }

        // Minimum and Maximum are kept in Button1 and Mode, which the game sends as one byte (-128 to 127).
        static bool IsRange(Interactable i) => i.Action == InteractableType.Button1 || i.Action == InteractableType.Mode;

        protected override void WriteInteractableState(RocketBinaryWriter writer, Interactable interactable)
        {
            if (IsRange(interactable)) writer.WriteInt32(interactable.State);
            else base.WriteInteractableState(writer, interactable);
        }

        protected override int ReadInteractableState(RocketBinaryReader reader, Interactable interactable) =>
            IsRange(interactable) ? reader.ReadInt32() : base.ReadInteractableState(reader, interactable);

        // ---- drawing ----

        public override void Awake()
        {
            base.Awake();
            if (IsCursor || GameManager.IsBatchMode) return;
            _bandFilter = emissiveRenderer.GetComponent<MeshFilter>();
            _band = _bandFilter.sharedMesh;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (_segments != null) Destroy(_segments);
        }

        /// <summary>Called for every change of Color, On and Power.</summary>
        public override void SetCustomColor(int index, bool emissive = false)
        {
            base.SetCustomColor(index, emissive);
            _changed = true;
        }

        public override void UpdateEachFrame()
        {
            base.UpdateEachFrame();
            if (_bandFilter == null || (!_changed && _minimum == Button1 && _maximum == Mode)) return;
            _changed = false;   // before reading: chips write from another thread
            _minimum = Button1;
            _maximum = Mode;
            Draw();
        }

        /// <summary>Without splits the original band is shown, otherwise a ring of our own takes its place.</summary>
        void Draw()
        {
            var colors = new List<int>();
            var starts = Segments(colors);
            var split = starts.Count > 0;
            _bandFilter.sharedMesh = split ? null : _band;
            var filter = segmentRenderer.GetComponent<MeshFilter>();
            if (!split)
            {
                filter.sharedMesh = null;
                return;
            }

            if (_segments == null)
            {
                _segments = new Mesh { name = "GaugeSegments" };
                _segments.MarkDynamic();
            }
            var vertices = new List<Vector3>();
            var parts = new List<List<int>>();
            var materials = new List<Material>();
            var lit = this.CheckEmissive(emissiveRenderer);
            for (var i = 0; i < starts.Count; i++)
            {
                var part = new List<int>();
                AddBand(vertices, part, starts[i], i + 1 < starts.Count ? starts[i + 1] : 1f);
                parts.Add(part);
                materials.Add(MaterialFor(colors[i], lit));
            }
            var lines = new List<int>();
            for (var i = 1; i < starts.Count; i++) AddLine(vertices, lines, starts[i]);
            parts.Add(lines);
            materials.Add(MaterialFor(-1, false));

            _segments.Clear();
            _segments.SetVertices(vertices);
            _segments.SetNormals(vertices.ConvertAll(v => Vector3.forward));
            _segments.SetUVs(0, vertices.ConvertAll(v => PalettePoint));
            _segments.subMeshCount = parts.Count;
            for (var i = 0; i < parts.Count; i++) _segments.SetTriangles(parts[i], i);
            _segments.RecalculateBounds();
            filter.sharedMesh = _segments;
            segmentRenderer.sharedMaterials = materials.ToArray();
            // The unlit material holds all colours; which one is told per part, as the game does for the original band.
            var block = new MaterialPropertyBlock();
            for (var i = 0; i < materials.Count; i++)
            {
                block.SetFloat(DiffuseIndexId, i < colors.Count ? colors[i] : (int)ColorType.Black);
                segmentRenderer.SetPropertyBlock(block, i);
            }
        }

        /// <summary>
        /// Start of each segment as a part of the needle's travel (0 to 1), with its colour. Empty when no split is on the scale.
        /// A split at or below Minimum colours the band from its start; one at or above Maximum isn't visible.
        /// </summary>
        List<float> Segments(List<int> colors)
        {
            var starts = new List<float>();
            var range = Math.Abs((double)_maximum - _minimum);   // the needle also uses the absolute range
            if (range == 0) return starts;
            var splits = new List<(int value, int split, int color)>();
            for (var n = 0; n < Splits; n++)
                if (Get(n, out var value, out var color) && value < _minimum + range)
                    splits.Add((value, n, color));
            if (splits.Count == 0) return starts;
            splits.Sort();   // by value; at the same value the highest split number wins
            starts.Add(0f);
            colors.Add(ColorState);
            foreach (var s in splits)
            {
                var start = (float)Math.Max(0, (s.value - (double)_minimum) / range);
                if (start <= starts[starts.Count - 1]) colors[colors.Count - 1] = s.color;
                else
                {
                    starts.Add(start);
                    colors.Add(s.color);
                }
            }
            return starts;
        }

        /// <summary>Point of the ring; the edges between its corners are straight.</summary>
        static Vector3 Point(float degrees, float radius, float height)
        {
            var fromMiddle = Mathf.Repeat(degrees - StartAngle, Facet) - Facet / 2;
            radius *= Mathf.Cos(Facet / 2 * Mathf.Deg2Rad) / Mathf.Cos(fromMiddle * Mathf.Deg2Rad);
            return new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad) * radius, Mathf.Sin(degrees * Mathf.Deg2Rad) * radius, height);
        }

        static void AddBand(List<Vector3> vertices, List<int> triangles, float from, float to)
        {
            float a = from * Travel, end = to * Travel;
            while (a < end)
            {
                var next = (Mathf.Floor(a / Facet + 0.0001f) + 1) * Facet;
                var b = Mathf.Min(end, next);
                AddQuad(vertices, triangles, Point(StartAngle + a, Inner, Height), Point(StartAngle + a, Outer, Height),
                    Point(StartAngle + b, Outer, Height), Point(StartAngle + b, Inner, Height));
                a = b;
            }
        }

        static void AddLine(List<Vector3> vertices, List<int> triangles, float at)
        {
            var degrees = StartAngle + at * Travel;
            var inner = Point(degrees, Inner - LineOverhang, LineHeight);
            var outer = Point(degrees, Outer + LineOverhang, LineHeight);
            var side = new Vector3(-Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad), 0) * (LineWidth / 2);
            AddQuad(vertices, triangles, inner - side, outer - side, outer + side, inner + side);
        }

        static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var i = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>
        /// Shared by all gauges and made the way the original band gets its colour: the game's lit material for that colour, or the
        /// unlit one for all colours, tinted with the colour's light. Colour -1 is the black of the lines.
        /// </summary>
        static Material MaterialFor(int color, bool lit)
        {
            var key = color * 2 + (lit ? 1 : 0);
            if (Materials.TryGetValue(key, out var material) && material != null) return material;
            var swatch = GameManager.GetColorSwatch(color < 0 ? (int)ColorType.Black : color);
            var value = color < 0 ? Color.black : swatch.Light;
            material = new Material(lit ? swatch.Emissive : GameManager.GetTextureArrayColorMaterial()) { name = "GaugeSegment" + key, color = value };
            material.SetColor("_EmissionColor", lit ? value : Color.black);
            if (lit) material.EnableKeyword("_EMISSION");
            else material.DisableKeyword("_EMISSION");
            return Materials[key] = material;
        }
    }
}
