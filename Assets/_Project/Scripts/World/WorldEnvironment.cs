using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Viento y cielo compartidos por todos los shaders del mundo.</summary>
    [ExecuteAlways]
    public sealed class WorldEnvironment : MonoBehaviour
    {
        static readonly int WindId = Shader.PropertyToID("_IAWind");
        static readonly int ZenithId = Shader.PropertyToID("_IASkyZenith");
        static readonly int HorizonId = Shader.PropertyToID("_IASkyHorizon");

        [SerializeField] Vector2 windDirection = new Vector2(0.8f, 0.6f);
        [SerializeField, Range(0f, 2f)] float windStrength = 0.55f;
        [SerializeField, Range(0f, 4f)] float windSpeed = 1.3f;
        [SerializeField] Color skyZenith = new Color(0.20f, 0.43f, 0.78f);
        [SerializeField] Color skyHorizon = new Color(0.72f, 0.83f, 0.92f);

        public Color SkyHorizon => skyHorizon;

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            Vector2 direction = windDirection.sqrMagnitude > 0.0001f ? windDirection.normalized : Vector2.right;
            Shader.SetGlobalVector(WindId, new Vector4(direction.x, direction.y, windStrength, windSpeed));
            Shader.SetGlobalColor(ZenithId, skyZenith);
            Shader.SetGlobalColor(HorizonId, skyHorizon);
        }
    }
}
