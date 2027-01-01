using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Contenido visible de un comedero o bebedero. Su origen está en el fondo del recipiente.</summary>
    public sealed class FillLevel : MonoBehaviour
    {
        [SerializeField] Transform content;

        public void Configure(Transform contentPart) => content = contentPart;

        /// <param name="level">De 0 (vacío) a 1 (lleno).</param>
        public void SetLevel(float level)
        {
            bool visible = level > 0.02f;
            if (content.gameObject.activeSelf != visible)
                content.gameObject.SetActive(visible);
            if (visible)
                content.localScale = new Vector3(1f, Mathf.Clamp01(level), 1f);
        }
    }
}
