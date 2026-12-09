
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TinyTactics.UI
{
    /// <summary>
    /// Đại diện cho một dòng thiết lập phím trong Settings.
    /// </summary>
    public sealed class KeybindRowUI : MonoBehaviour
    {
        [Header("Binding")]
        [SerializeField] private string actionName;
        [SerializeField] private string bindingPartName;

        [Header("UI")]
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private TMP_Text keyLabel;
        [SerializeField] private Button rebindButton;

        public string ActionName => actionName;
        public string BindingPartName => bindingPartName;

        public Button RebindButton => rebindButton;

        public void SetKeyText(string value)
        {
            keyLabel.text = value;
        }

        public void SetActionText(string value)
        {
            actionLabel.text = value;
        }
    }
}
