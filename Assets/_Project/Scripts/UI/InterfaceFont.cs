using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace ImperioAnimal.UI
{
    /// <summary>
    /// Aplica la fuente preparada a una interfaz. Es una referencia directa de la escena porque la misma
    /// fuente indicada desde la hoja de estilos se perdía, sin error visible, en el juego compilado.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class InterfaceFont : MonoBehaviour
    {
        [SerializeField] FontAsset font;

        public void Configure(FontAsset fontAsset) => font = fontAsset;

        void Start() => GetComponent<UIDocument>().rootVisualElement.style.unityFontDefinition = new StyleFontDefinition(font);
    }
}
