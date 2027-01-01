using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Tramo de valla o puerta entre dos postes. Se adapta a cualquier longitud y desnivel.</summary>
    public sealed class LinearPanel : MonoBehaviour
    {
        public const float OpenAngle = 84f;
        const float DegreesPerSecond = 160f;

        [SerializeField] Transform startPost;
        [SerializeField] Transform endPost;
        [Tooltip("Piezas de un metro a lo largo de Z que se estiran de poste a poste.")]
        [SerializeField] Transform[] spans;
        [Tooltip("Solo puertas: hoja que gira sobre el primer poste.")]
        [SerializeField] Transform door;

        float[] _spanHeights;
        float _doorHeight, _angle, _targetAngle;
        Vector3 _direction = Vector3.forward;

        public void Configure(Transform start, Transform end, Transform[] spanParts, Transform doorPart)
        {
            startPost = start;
            endPost = end;
            spans = spanParts;
            door = doorPart;
        }

        public void Fit(Vector3 start, Vector3 end)
        {
            if (_spanHeights == null)
            {
                _spanHeights = new float[spans.Length];
                for (int i = 0; i < spans.Length; i++)
                    _spanHeights[i] = spans[i].localPosition.y;
                _doorHeight = door != null ? door.localPosition.y : 0f;
            }
            transform.SetPositionAndRotation(start, Quaternion.identity);
            startPost.position = start;
            endPost.position = end;
            _direction = end - start;
            float length = Mathf.Max(0.01f, _direction.magnitude);
            Quaternion rotation = Quaternion.LookRotation(_direction, Vector3.up);
            for (int i = 0; i < spans.Length; i++)
            {
                spans[i].SetPositionAndRotation(start + Vector3.up * _spanHeights[i], rotation);
                spans[i].localScale = new Vector3(1f, 1f, length);
            }
            if (door != null)
            {
                door.position = start + Vector3.up * _doorHeight;
                door.localScale = new Vector3(1f, 1f, length);
                PoseDoor();
            }
        }

        public void SetOpen(bool open, bool animate)
        {
            _targetAngle = open ? OpenAngle : 0f;
            if (!animate)
                _angle = _targetAngle;
            if (door != null)
                PoseDoor();
            enabled = animate;
        }

        void Awake() => enabled = false;

        void Update()
        {
            _angle = Mathf.MoveTowards(_angle, _targetAngle, DegreesPerSecond * Time.deltaTime);
            PoseDoor();
            if (_angle == _targetAngle)
                enabled = false;
        }

        void PoseDoor() => door.rotation = Quaternion.AngleAxis(_angle, Vector3.up) * Quaternion.LookRotation(_direction, Vector3.up);
    }
}
