using System.Collections;
using UnityEngine;

namespace LabSW.View
{
    public class CameraEffects : MonoBehaviour
    {
        private Vector3 basePosition;
        private Coroutine shakeCoroutine;

        private void Awake()
        {
            basePosition = transform.localPosition;
        }

        public void Shake(float duration = 0.20f, float magnitude = 0.08f)
        {
            if (!gameObject.activeInHierarchy) return;

            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
                transform.localPosition = basePosition;
            }

            shakeCoroutine = StartCoroutine(ShakeRoutine(duration, magnitude));
        }

        public void ResetCamera()
        {
            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
                shakeCoroutine = null;
            }
            transform.localPosition = basePosition;
        }

        private IEnumerator ShakeRoutine(float duration, float magnitude)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float damper = 1f - Mathf.Clamp01(elapsed / duration);

                float offsetX = Random.Range(-1f, 1f) * magnitude * damper;
                float offsetY = Random.Range(-1f, 1f) * magnitude * damper;

                transform.localPosition = basePosition + new Vector3(offsetX, offsetY, 0f);
                yield return null;
            }

            transform.localPosition = basePosition;
            shakeCoroutine = null;
        }
    }
}