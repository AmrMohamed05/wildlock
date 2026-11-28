using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Top-right parchment HUD tracker rendering active primary and optional story objectives.
    /// </summary>
    public class ObjectiveView : MonoBehaviour
    {
        public struct Entry
        {
            public string text;
            public bool optional;
        }

        [Header("UI Elements")]
        public GameObject panelRoot;
        public TMP_Text headerText;
        public TMP_Text objectivesBodyText;

        private Coroutine _pulseCoroutine;

        private void Awake()
        {
            ObjectiveManager.Instance?.RegisterView(this);
        }

        /// <summary>
        /// Renders the current objective list and pulses briefly when objectives advance.
        /// </summary>
        public void SetObjectives(List<Entry> entries, bool animateUpdate)
        {
            if (panelRoot == null || objectivesBodyText == null) return;

            if (entries == null || entries.Count == 0)
            {
                objectivesBodyText.text = "<color=#B8AA96>Explore Wildlock</color>";
                return;
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                if (entries[i].optional)
                {
                    sb.Append("<color=#D4B46A>• [Optional] ").Append(entries[i].text).Append("</color>");
                }
                else
                {
                    sb.Append("<color=#FFF6E5>► ").Append(entries[i].text).Append("</color>");
                }
            }
            objectivesBodyText.text = sb.ToString();

            if (animateUpdate && gameObject.activeInHierarchy)
            {
                if (_pulseCoroutine != null) StopCoroutine(_pulseCoroutine);
                _pulseCoroutine = StartCoroutine(PulseHeaderRoutine());
            }
        }

        private IEnumerator PulseHeaderRoutine()
        {
            if (headerText == null) yield break;
            Color orig = new Color(0.95f, 0.78f, 0.35f, 1f);
            headerText.color = Color.white;
            yield return new WaitForSecondsRealtime(0.45f);
            headerText.color = orig;
        }
    }
}
