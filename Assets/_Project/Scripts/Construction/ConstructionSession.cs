using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>
    /// Única puerta para modificar lo construido: valida cada orden, la aplica y la apunta en el historial.
    /// No depende de la interfaz, así que la usarán igual el jugador, las pruebas y, más adelante, el servidor.
    /// </summary>
    public sealed class ConstructionSession
    {
        const int HistoryLimit = 200;
        /// <summary>Parte del coste que se recupera al eliminar. Deshacer lo devuelve todo.</summary>
        public const float RefundShare = 0.5f;
        const float MinGateLength = 2f;
        const float MaxGateLength = 5f;
        const float JointRadius = 1.2f;
        const float AlignDegrees = 8f;

        readonly IWorldGround _ground;
        readonly IVegetation _vegetation;
        readonly List<ConstructionChange> _undo = new List<ConstructionChange>();
        readonly List<ConstructionChange> _redo = new List<ConstructionChange>();
        readonly List<int> _plants = new List<int>();

        /// <summary>Quién paga las obras. Sin cartera, construir es gratis.</summary>
        public IWallet Wallet { get; set; }

        public ConstructionSession(BuildableCatalog catalog, IWorldGround ground, IVegetation vegetation)
        {
            _ground = ground;
            _vegetation = vegetation;
            State = new ConstructionState(catalog);
            Rules = new PlacementRules(State, ground);
        }

        public ConstructionState State { get; }
        public PlacementRules Rules { get; }
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Céntimos que cuesta construir estas piezas.</summary>
        public long CostOf(IReadOnlyList<PlacedRecord> records)
        {
            long total = 0;
            foreach (PlacedRecord record in records)
                total += CostOf(record);
            return total;
        }

        public long RefundFor(int id) => State.TryGet(id, out PlacedRecord record) ? (long)(CostOf(record) * RefundShare) : 0;

        public bool CanAfford(long cents) => Wallet == null || Wallet.CanPay(cents);

        long CostOf(in PlacedRecord record) => (long)Math.Round(State.Catalog.Get(record.definition).cost * 100.0);

        public PlacedRecord PlanObject(BuildableDefinition definition, Vector2 position, float yaw)
        {
            var point = new Vector3(position.x, Rules.RestingHeight(definition, position, yaw), position.y);
            return new PlacedRecord { definition = definition.id, start = point, end = point, yaw = Mathf.Repeat(yaw, 360f) };
        }

        /// <summary>Divide una línea en tramos iguales apoyados en el terreno.</summary>
        public void PlanLine(BuildableDefinition definition, Vector3 start, Vector3 end, List<PlacedRecord> sections)
        {
            sections.Clear();
            float length = new Vector2(end.x - start.x, end.z - start.z).magnitude;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / definition.sectionLength));
            Vector3 previous = OnGround(start);
            for (int i = 1; i <= count; i++)
            {
                Vector3 next = OnGround(Vector3.Lerp(start, end, i / (float)count));
                sections.Add(new PlacedRecord { definition = definition.id, start = previous, end = next });
                previous = next;
            }
        }

        public PlacementIssue CheckLine(IReadOnlyList<PlacedRecord> sections)
        {
            float length = sections.Sum(s => s.Length);
            if (length < 1f)
                return PlacementIssue.TooShort;
            if (length > PlacementRules.MaxLineLength)
                return PlacementIssue.TooLong;
            foreach (PlacedRecord section in sections)
            {
                PlacementIssue issue = Rules.Check(section);
                if (issue != PlacementIssue.None)
                    return issue;
            }
            return PlacementIssue.None;
        }

        public PlacementIssue PlaceObject(BuildableDefinition definition, Vector2 position, float yaw, out int id)
        {
            PlacedRecord record = PlanObject(definition, position, yaw);
            id = 0;
            PlacementIssue issue = Rules.Check(record);
            if (issue != PlacementIssue.None)
                return issue;
            record.id = id = State.NewId();
            return Execute(Array.Empty<PlacedRecord>(), new[] { record });
        }

        public PlacementIssue PlaceLine(BuildableDefinition definition, Vector3 start, Vector3 end)
        {
            var sections = new List<PlacedRecord>();
            PlanLine(definition, start, end, sections);
            PlacementIssue issue = CheckLine(sections);
            if (issue != PlacementIssue.None)
                return issue;
            PlacedRecord[] records = sections.ToArray();
            for (int i = 0; i < records.Length; i++)
                records[i].id = State.NewId();
            return Execute(Array.Empty<PlacedRecord>(), records);
        }

        public PlacementIssue CheckGate(int fenceId)
        {
            if (!State.TryGet(fenceId, out PlacedRecord fence) || State.Catalog.Get(fence.definition).kind != BuildableKind.Fence)
                return PlacementIssue.NeedsFence;
            return fence.Length < MinGateLength ? PlacementIssue.TooShort : PlacementIssue.None;
        }

        /// <summary>Cambia un tramo de valla por una puerta de su misma longitud.</summary>
        public PlacementIssue PlaceGate(BuildableDefinition gate, int fenceId, out int id)
        {
            id = 0;
            PlacementIssue issue = CheckGate(fenceId);
            if (issue != PlacementIssue.None)
                return issue;
            State.TryGet(fenceId, out PlacedRecord fence);
            PlacedRecord record = fence;
            record.definition = gate.id;
            record.open = false;
            record.id = id = State.NewId();
            return Execute(new[] { fence }, new[] { record });
        }

        /// <summary>
        /// Otro extremo de una puerta que parte de <paramref name="start"/> hacia donde se apunta. Por orden: llega
        /// justo a un poste cercano, sigue la línea de la valla de la que parte, o respeta el ángulo pedido.
        /// </summary>
        /// <param name="angleStep">Grados entre orientaciones; 0 = libre.</param>
        public Vector3 AimGate(BuildableDefinition gate, Vector3 start, Vector3 aim, float angleStep)
        {
            if (State.TryFindJoint(gate, aim, JointRadius, out Vector3 joint))
            {
                float gap = new Vector2(joint.x - start.x, joint.z - start.z).magnitude;
                if (gap >= MinGateLength && gap <= MaxGateLength)
                    return joint;
            }

            float yaw = Mathf.Atan2(aim.x - start.x, aim.z - start.z) * Mathf.Rad2Deg;
            float aligned = angleStep > 0f ? Mathf.Round(yaw / angleStep) * angleStep : yaw;
            float closest = AlignDegrees;
            var nearby = new List<PlacedRecord>();
            State.FindInArea(new Rect(start.x - 0.1f, start.z - 0.1f, 0.2f, 0.2f), nearby);
            foreach (PlacedRecord section in nearby)
            {
                if (!State.Catalog.Get(section.definition).IsFenceLike || (!SamePoint(section.start, start) && !SamePoint(section.end, start)))
                    continue;
                float along = Mathf.Atan2(section.end.x - section.start.x, section.end.z - section.start.z) * Mathf.Rad2Deg;
                foreach (float candidate in new[] { along, along + 180f })
                {
                    float difference = Mathf.Abs(Mathf.DeltaAngle(yaw, candidate));
                    if (difference < closest)
                    {
                        closest = difference;
                        aligned = candidate;
                    }
                }
            }
            return OnGround(start + Quaternion.Euler(0f, aligned, 0f) * Vector3.forward * gate.sectionLength);
        }

        public PlacedRecord PlanGate(BuildableDefinition gate, Vector3 start, Vector3 end) =>
            new PlacedRecord { definition = gate.id, start = OnGround(start), end = OnGround(end) };

        /// <summary>Comprueba una puerta suelta. Si coincide con un tramo de valla, vale: lo sustituirá.</summary>
        public PlacementIssue CheckGate(in PlacedRecord gate)
        {
            if (gate.Length < MinGateLength - 0.01f)
                return PlacementIssue.TooShort;
            if (gate.Length > MaxGateLength + 0.01f)
                return PlacementIssue.TooLong;
            return Rules.Check(gate, FindFenceBetween(gate.start, gate.end));
        }

        /// <summary>Coloca una puerta entre dos puntos, haya o no valla en ellos.</summary>
        public PlacementIssue PlaceGate(BuildableDefinition gate, Vector3 start, Vector3 end, out int id)
        {
            id = 0;
            PlacedRecord record = PlanGate(gate, start, end);
            PlacementIssue issue = CheckGate(record);
            if (issue != PlacementIssue.None)
                return issue;
            int fence = FindFenceBetween(record.start, record.end);
            PlacedRecord[] replaced = State.TryGet(fence, out PlacedRecord section) ? new[] { section } : Array.Empty<PlacedRecord>();
            record.id = id = State.NewId();
            return Execute(replaced, new[] { record });
        }

        public bool ToggleGate(int id)
        {
            if (!State.TryGet(id, out PlacedRecord gate) || State.Catalog.Get(gate.definition).kind != BuildableKind.Gate)
                return false;
            PlacedRecord toggled = gate;
            toggled.open = !gate.open;
            Execute(new[] { gate }, new[] { toggled });
            return true;
        }

        public PlacementIssue MoveObject(int id, Vector2 position, float yaw)
        {
            if (!State.TryGet(id, out PlacedRecord current))
                throw new ArgumentException($"La pieza {id} no existe.", nameof(id));
            PlacedRecord moved = PlanObject(State.Catalog.Get(current.definition), position, yaw);
            PlacementIssue issue = Rules.Check(moved, id);
            if (issue != PlacementIssue.None)
                return issue;
            moved.id = id;
            return Execute(new[] { current }, new[] { moved });
        }

        public bool Delete(int id)
        {
            if (!State.TryGet(id, out PlacedRecord record))
                return false;
            Execute(new[] { record }, Array.Empty<PlacedRecord>());
            return true;
        }

        public bool Undo() => Step(_undo, _redo);
        public bool Redo() => Step(_redo, _undo);

        /// <summary>Carga una partida. El historial se vacía: sus cambios ya no corresponden a este mundo.</summary>
        public int Restore(ConstructionSnapshot snapshot)
        {
            _undo.Clear();
            _redo.Clear();
            return State.Restore(snapshot);
        }

        PlacementIssue Execute(PlacedRecord[] removed, PlacedRecord[] added)
        {
            long money = 0;
            foreach (PlacedRecord record in added)
            {
                if (!Array.Exists(removed, r => r.id == record.id))
                    money -= CostOf(record);
            }
            foreach (PlacedRecord record in removed)
            {
                if (!Array.Exists(added, r => r.id == record.id))
                    money += (long)(CostOf(record) * RefundShare);
            }
            if (!CanAfford(-money))
                return PlacementIssue.NoMoney;

            _plants.Clear();
            foreach (PlacedRecord record in added)
                _vegetation.FindInArea(State.FootprintOf(record), State.Catalog.Get(record.definition).clearMargin, _plants);

            var change = new ConstructionChange { Removed = removed, Added = added, ClearedVegetation = _plants.Distinct().ToArray(), Money = money };
            _redo.Clear();
            _undo.Add(change.Inverse());
            if (_undo.Count > HistoryLimit)
                _undo.RemoveAt(0);
            Apply(change);
            return PlacementIssue.None;
        }

        void Apply(ConstructionChange change)
        {
            // Primero el dinero: quien escuche el cambio ya ve el saldo correcto.
            if (change.Money != 0)
                Wallet?.Move(change.Money);
            State.Apply(change);
        }

        bool Step(List<ConstructionChange> from, List<ConstructionChange> to)
        {
            if (from.Count == 0)
                return false;
            ConstructionChange change = from[^1];
            if (!CanAfford(-change.Money))
                return false;
            from.RemoveAt(from.Count - 1);
            to.Add(change.Inverse());
            Apply(change);
            return true;
        }

        int FindFenceBetween(Vector3 a, Vector3 b)
        {
            var nearby = new List<PlacedRecord>();
            State.FindInArea(OrientedRect.FromSegment(a, b, 0.1f).Bounds(), nearby);
            foreach (PlacedRecord record in nearby)
            {
                bool same = (SamePoint(record.start, a) && SamePoint(record.end, b)) || (SamePoint(record.start, b) && SamePoint(record.end, a));
                if (same && State.Catalog.Get(record.definition).kind == BuildableKind.Fence)
                    return record.id;
            }
            return 0;
        }

        static bool SamePoint(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < 0.0025f;

        Vector3 OnGround(Vector3 point) => new Vector3(point.x, _ground.GetHeight(point.x, point.z), point.z);
    }
}
