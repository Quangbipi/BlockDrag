using DG.Tweening;
using UnityEngine;

namespace Gameplay.BlockDrag
{
    /// <summary>
    /// Bàn tay hướng dẫn (world space): hiện ở khối trong khay → nhấn → kéo tới ô mục tiêu → nhả → mờ dần, lặp vô hạn.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TutorialHandPointer : MonoBehaviour
    {
        [Header("Sprites")]
        [SerializeField] private Sprite idleSprite;
        [Tooltip("Sprite lúc nhấn giữ khối (để trống = dùng idleSprite)")]
        [SerializeField] private Sprite pressSprite;

        [Header("Layout")]
        [Tooltip("Chiều cao bàn tay tính theo số ô grid")]
        [SerializeField, Min(0.1f)] private float heightInCells = 1.6f;
        [Tooltip("Vị trí đầu ngón tay so với tâm sprite, tính theo tỉ lệ kích thước sprite (-0.5..0.5)")]
        [SerializeField] private Vector2 fingerTipOffset = new Vector2(-0.32f, 0.37f);
        [SerializeField] private int sortingOrder = 100;

        [Header("Timing (giây)")]
        [SerializeField, Min(0f)] private float appearDuration = 0.25f;
        [SerializeField, Min(0f)] private float pressDuration = 0.15f;
        [SerializeField, Min(0.05f)] private float moveDuration = 0.9f;
        [SerializeField] private Ease moveEase = Ease.InOutSine;
        [SerializeField, Min(0f)] private float releaseDuration = 0.15f;
        [SerializeField, Min(0f)] private float fadeDuration = 0.25f;
        [SerializeField, Min(0f)] private float loopDelay = 0.4f;
        [SerializeField, Range(0.5f, 1f)] private float pressScale = 0.9f;

        private SpriteRenderer spriteRenderer;
        private Sequence sequence;
        private Vector3 fromTip;
        private Vector3 toTip;
        private Vector3 baseScale = Vector3.one;
        private bool hasPath;

        private SpriteRenderer Renderer => spriteRenderer != null ? spriteRenderer : spriteRenderer = GetComponent<SpriteRenderer>();

        /// <summary>
        /// Bắt đầu lặp animation kéo từ from tới to (toạ độ world của đầu ngón tay)
        /// </summary>
        public void Play(Vector3 from, Vector3 to, float cellSize)
        {
            fromTip = from;
            toTip = to;
            hasPath = true;

            SpriteRenderer sr = Renderer;
            sr.sprite = idleSprite;
            sr.sortingOrder = sortingOrder;

            float spriteHeight = idleSprite != null ? idleSprite.bounds.size.y : 1f;
            float targetHeight = heightInCells * (cellSize > 0f ? cellSize : 1f);
            float scale = spriteHeight > 0f ? targetHeight / spriteHeight : 1f;
            baseScale = new Vector3(scale, scale, 1f);

            gameObject.SetActive(true);
            Restart();
        }

        /// <summary>Ẩn tạm (người chơi đang kéo)</summary>
        public void Pause()
        {
            KillSequence();
            SetAlpha(0f);
        }

        /// <summary>Hiện lại và chạy từ đầu</summary>
        public void Resume()
        {
            if (!hasPath) return;
            gameObject.SetActive(true);
            Restart();
        }

        /// <summary>Dừng hẳn và tắt bàn tay</summary>
        public void Stop()
        {
            hasPath = false;
            KillSequence();
            gameObject.SetActive(false);
        }

        private void Restart()
        {
            KillSequence();

            Vector3 from = TipToPosition(fromTip, 1f);
            Vector3 to = TipToPosition(toTip, pressScale);

            transform.position = from;
            transform.localScale = baseScale;
            Renderer.sprite = idleSprite;
            SetAlpha(0f);

            sequence = DOTween.Sequence()
                .AppendCallback(() =>
                {
                    transform.position = TipToPosition(fromTip, 1f);
                    transform.localScale = baseScale;
                    Renderer.sprite = idleSprite;
                    SetAlpha(0f);
                })
                .Append(Renderer.DOFade(1f, appearDuration))
                .AppendCallback(() => Renderer.sprite = pressSprite != null ? pressSprite : idleSprite)
                .Append(transform.DOScale(baseScale * pressScale, pressDuration))
                .Join(transform.DOMove(TipToPosition(fromTip, pressScale), pressDuration))
                .Append(transform.DOMove(to, moveDuration).SetEase(moveEase))
                .AppendCallback(() => Renderer.sprite = idleSprite)
                .Append(transform.DOScale(baseScale, releaseDuration))
                .Join(transform.DOMove(TipToPosition(toTip, 1f), releaseDuration))
                .Append(Renderer.DOFade(0f, fadeDuration))
                .AppendInterval(loopDelay)
                .SetLoops(-1)
                .SetLink(gameObject);
        }

        /// <summary>
        /// Vị trí tâm sprite để đầu ngón tay nằm đúng tip, với scale = baseScale * scaleFactor
        /// </summary>
        private Vector3 TipToPosition(Vector3 tip, float scaleFactor)
        {
            if (idleSprite == null) return tip;
            Vector2 size = idleSprite.bounds.size;
            Vector3 offset = new Vector3(
                fingerTipOffset.x * size.x * baseScale.x * scaleFactor,
                fingerTipOffset.y * size.y * baseScale.y * scaleFactor,
                0f);
            Vector3 pos = tip - offset;
            pos.z = transform.position.z;
            return pos;
        }

        private void SetAlpha(float alpha)
        {
            SpriteRenderer sr = Renderer;
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        private void KillSequence()
        {
            if (sequence != null)
            {
                sequence.Kill();
                sequence = null;
            }
        }

        private void OnDestroy()
        {
            KillSequence();
        }
    }
}
