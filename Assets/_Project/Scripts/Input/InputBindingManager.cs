
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinyTactics.Input
{
    /// <summary>
    /// Quản lý việc lưu, nạp và khôi phục cấu hình phím.
    /// Được sử dụng chung bởi Main Menu và Gameplay.
    /// </summary>
    public static class InputBindingManager
    {
        private const string BindingKey = "InputBindingOverrides";

        /// <summary>
        /// Nạp cấu hình phím đã lưu vào Input Action Asset.
        /// </summary>
        public static void Load(InputActionAsset asset)
        {
            if (asset == null)
                return;

            string json = PlayerPrefs.GetString(
                BindingKey,
                string.Empty);

            if (string.IsNullOrEmpty(json))
                return;

            asset.LoadBindingOverridesFromJson(json);
        }

        /// <summary>
        /// Lưu toàn bộ binding overrides.
        /// </summary>
        public static void Save(InputActionAsset asset)
        {
            if (asset == null)
                return;

            string json = asset.SaveBindingOverridesAsJson();

            PlayerPrefs.SetString(BindingKey, json);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Xóa override của một binding cụ thể.
        /// </summary>
        public static void ResetBinding(
            InputAction action,
            int bindingIndex)
        {
            if (action == null)
                return;

            if (bindingIndex < 0 ||
                bindingIndex >= action.bindings.Count)
                return;

            action.RemoveBindingOverride(bindingIndex);
        }
    }
}
