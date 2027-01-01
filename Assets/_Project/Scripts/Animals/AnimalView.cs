using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Cuerpo visible de un animal cercano o a media distancia.</summary>
    [RequireComponent(typeof(AnimalRig))]
    public sealed class AnimalView : MonoBehaviour
    {
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int YouthId = Shader.PropertyToID("_Youth");
        static readonly int ProductId = Shader.PropertyToID("_Product");
        const int MediumFrameSkip = 3;
        const float LookSeconds = 0.5f;

        AnimalRig _rig;
        IWorldGround _ground;
        Vector2 _shown;
        Renderer[] _parts;
        MaterialPropertyBlock _block;
        float _heading, _speed, _turn, _skipped, _nextLook;

        public Animal Animal { get; private set; }
        /// <summary>Modelo con el que se creó. Si el animal crece y cambia, hay que crear otro cuerpo.</summary>
        public GameObject Prefab { get; private set; }

        public void Bind(Animal animal, GameObject prefab, IWorldGround ground)
        {
            Prefab = prefab;
            Animal = animal;
            _ground = ground;
            _rig = GetComponent<AnimalRig>();
            _rig.SetSeed(animal.coatSeed + animal.id * 0.7f);
            _block = new MaterialPropertyBlock();
            _parts = GetComponentsInChildren<Renderer>(true);
            RefreshLook();
            name = animal.name;
            Teleport();
            _rig.Snap(new AnimalPose { Activity = animal.Activity, RimHeight = animal.RimHeight }, ground);
        }

        /// <param name="deltaTime">Segundos de simulación; 0 en pausa.</param>
        public void Refresh(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;
            if ((Animal.position - _shown).sqrMagnitude > 9f)
                Teleport();

            // A media distancia el cálculo llega a saltos: se suaviza para que el movimiento sea continuo.
            float t = 1f - Mathf.Exp(-(Animal.Level == DetailLevel.Near ? 22f : 7f) * deltaTime);
            Vector2 next = Vector2.Lerp(_shown, Animal.position, t);
            float heading = Mathf.LerpAngle(_heading, Animal.heading, t), blend = 1f - Mathf.Exp(-10f * deltaTime);
            _speed = Mathf.Lerp(_speed, Vector2.Distance(next, _shown) / deltaTime, blend);
            _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_heading, heading) / deltaTime, blend);
            _shown = next;
            _heading = heading;
            Place();
            if (Time.time > _nextLook)
                RefreshLook();

            _skipped += deltaTime;
            if (Animal.Level != DetailLevel.Near && (Time.frameCount + Animal.id) % MediumFrameSkip != 0)
                return;
            _rig.Animate(new AnimalPose { Activity = Animal.Activity, Speed = _speed, Turn = _turn, RimHeight = Animal.RimHeight }, _skipped, _ground);
            _skipped = 0f;
        }

        /// <summary>Lana sin esquilar y tamaño, que cambian despacio.</summary>
        void RefreshLook()
        {
            _nextLook = Time.time + LookSeconds;
            _block.SetFloat(SeedId, Animal.coatSeed);
            _block.SetFloat(ProductId, Animal.ProductLevel);
            _block.SetFloat(YouthId, 1f - Animal.Growth);
            _rig.SetYouth(1f - Animal.Growth);
            foreach (Renderer part in _parts)
                part.SetPropertyBlock(_block);
            transform.localScale = Vector3.one * Animal.Scale;
        }

        void Teleport()
        {
            _shown = Animal.position;
            _heading = Animal.heading;
            _speed = _turn = 0f;
            Place();
        }

        void Place() => transform.SetPositionAndRotation(new Vector3(_shown.x, _ground.GetHeight(_shown.x, _shown.y), _shown.y), Quaternion.Euler(0f, _heading, 0f));
    }
}
