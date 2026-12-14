using UnityEngine;
using UnityEngine.UI;

namespace TinyTactics.UI
{
    public sealed class GuidePanelUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject guidePanel;
        [SerializeField] private Button openGuideButton;
        [SerializeField] private Button closeGuideButton;

        private bool isConfigured;

        private void Awake()
        {
            if (guidePanel == null)
            {
                Debug.LogError("[GuidePanelUI] Guide Panel chưa được gán.", this);
                return;
            }

            if (guidePanel == gameObject)
            {
                Debug.LogError(
                    "[GuidePanelUI] Hãy đặt script trên một object luôn active bên ngoài Guide Panel.",
                    this);
                return;
            }

            isConfigured = true;
            guidePanel.SetActive(false);

            if (openGuideButton == null)
                Debug.LogError("[GuidePanelUI] Open Guide Button chưa được gán.", this);

            if (closeGuideButton == null)
                Debug.LogError("[GuidePanelUI] Close Guide Button chưa được gán.", this);
        }

        private void OnEnable()
        {
            if (!isConfigured)
                return;

            if (openGuideButton != null)
                openGuideButton.onClick.AddListener(OpenGuidePanel);

            if (closeGuideButton != null)
                closeGuideButton.onClick.AddListener(CloseGuidePanel);
        }

        private void OnDisable()
        {
            if (openGuideButton != null)
                openGuideButton.onClick.RemoveListener(OpenGuidePanel);

            if (closeGuideButton != null)
                closeGuideButton.onClick.RemoveListener(CloseGuidePanel);
        }

        public void OpenGuidePanel()
        {
            if (isConfigured)
                guidePanel.SetActive(true);
        }

        public void CloseGuidePanel()
        {
            if (isConfigured)
                guidePanel.SetActive(false);
        }
    }
}
