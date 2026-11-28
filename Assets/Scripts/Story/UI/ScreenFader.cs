using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Persistent lightweight full-screen fade overlay used for seamless interior/exterior doorway dips.
    /// Automatically instantiates itself on first request so scenes require zero extra manual setup.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        private static ScreenFader _instance;

        private CanvasGroup _canvasGroup;
        private Coroutine _activeFade;

        public static bool IsFading { get; private set; }

        private static ScreenFader EnsureInstance()
        {
            if (_instance != null) return _instance;

            GameObject go = new GameObject("StoryScreenFader");
            DontDestroyOnLoad(go);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 92;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject imgGo = new GameObject("FadeQuad");
            imgGo.transform.SetParent(go.transform, false);
            RectTransform rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = imgGo.AddComponent<Image>();
            img.color = new Color(0.04f, 0.02f, 0.01f, 1f);
            img.raycastTarget = false;

            _instance = go.AddComponent<ScreenFader>();
            _instance._canvasGroup = go.AddComponent<CanvasGroup>();
            _instance._canvasGroup.alpha = 0f;
            _instance._canvasGroup.blocksRaycasts = false;
            _instance._canvasGroup.interactable = false;
            return _instance;
        }

        /// <summary>
        /// Dips smoothly to dark frontier sepia-black, invokes midAction at full opacity, and fades back in.
        /// </summary>
        public static void PlayQuickDip(float fadeOutDuration, Action midAction, float fadeInDuration)
        {
            ScreenFader fader = EnsureInstance();
            if (fader._activeFade != null)
            {
                fader.StopCoroutine(fader._activeFade);
            }
            fader._activeFade = fader.StartCoroutine(fader.DipRoutine(fadeOutDuration, midAction, fadeInDuration));
        }

        private IEnumerator DipRoutine(float outDur, Action midAction, float inDur)
        {
            IsFading = true;
            float t = 0f;
            float startAlpha = _canvasGroup.alpha;
            outDur = Mathf.Max(0.05f, outDur);
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, Mathf.SmoothStep(0f, 1f, t / outDur));
                yield return null;
            }
            _canvasGroup.alpha = 1f;

            try
            {
                midAction?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            // Brief single-frame settle so camera/lighting snap cleanly behind the curtain
            yield return null;

            t = 0f;
            inDur = Mathf.Max(0.05f, inDur);
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, t / inDur));
                yield return null;
            }
            _canvasGroup.alpha = 0f;
            IsFading = false;
            _activeFade = null;
        }
    }
}
