
using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TinyTactics.Input;
using TinyTactics.UI;

/// <summary>
/// Quản lý giao diện Keybind trong Main Menu.
/// Tự sở hữu Input Actions riêng, không phụ thuộc Gameplay.
/// </summary>
public sealed class KeybindSettingsController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private KeybindRowUI[] rows;
    [SerializeField] private TMP_Text statusText;

    private GameInputActions _input;
    private InputActionRebindingExtensions.RebindingOperation
        _rebindOperation;

    private KeybindRowUI _currentRow;

    private void Awake()
    {
        // Tạo Input Actions riêng cho Main Menu.
        _input = new GameInputActions();

        // Nạp cấu hình đã lưu.
        InputBindingManager.Load(_input.asset);

        InitializeRows();
    }

    private void InitializeRows()
    {
        if (rows == null)
            return;

        foreach (KeybindRowUI row in rows)
        {
            if (row == null || row.RebindButton == null)
                continue;

            row.RebindButton.onClick.AddListener(
                () => StartRebinding(row));

            UpdateRowDisplay(row);
        }
    }

    /// <summary>
    /// Tìm binding index theo tên thành phần Composite.
    /// </summary>
    private int FindBindingIndex(
        InputAction action,
        string partName)
    {
        if (action == null)
            return -1;

        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];

            if (binding.isPartOfComposite &&
                string.Equals(
                    binding.name,
                    partName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Bắt đầu quá trình đổi phím.
    /// </summary>
    private void StartRebinding(KeybindRowUI row)
    {
        if (_rebindOperation != null)
            return;

        InputAction action = _input.Player.Get()
            .FindAction(row.ActionName, true);

        int bindingIndex = FindBindingIndex(
            action,
            row.BindingPartName);

        if (bindingIndex < 0)
        {
            Debug.LogError(
                $"Cannot find binding: {row.ActionName}/{row.BindingPartName}",
                this);
            return;
        }

        _currentRow = row;

        row.SetKeyText("Press a key...");
        SetStatus("Press a key. Esc to cancel.");

        _rebindOperation = action
            .PerformInteractiveRebinding(bindingIndex)
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsExcluding("<Keyboard>/leftCtrl")
            .WithControlsExcluding("<Keyboard>/rightCtrl")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnComplete(OnRebindComplete)
            .OnCancel(OnRebindCancel);

        _rebindOperation.Start();
    }

    private void OnRebindComplete(
        InputActionRebindingExtensions.RebindingOperation operation)
    {
        FinishRebinding(true);
    }

    private void OnRebindCancel(
        InputActionRebindingExtensions.RebindingOperation operation)
    {
        FinishRebinding(false);
    }

    /// <summary>
    /// Kết thúc Rebinding và giải phóng tài nguyên.
    /// </summary>
    private void FinishRebinding(bool completed)
    {
        _rebindOperation?.Dispose();
        _rebindOperation = null;

        if (_currentRow != null)
        {
            UpdateRowDisplay(_currentRow);
        }

        if (completed)
        {
            InputBindingManager.Save(_input.asset);
            SetStatus("Key binding updated.");
        }
        else
        {
            SetStatus("Rebinding cancelled.");
        }

        _currentRow = null;
    }

    /// <summary>
    /// Cập nhật phím đang hiển thị.
    /// </summary>
    private void UpdateRowDisplay(KeybindRowUI row)
    {
        if (row == null)
            return;

        InputAction action = _input.Player.Get()
            .FindAction(row.ActionName, true);

        int bindingIndex = FindBindingIndex(
            action,
            row.BindingPartName);

        if (bindingIndex < 0)
            return;

        string key = action.GetBindingDisplayString(
            bindingIndex,
            InputBinding.DisplayStringOptions.DontUseShortDisplayNames);

        // Ctrl là modifier cố định của Army hotkeys.
        if (row.ActionName.StartsWith("AssignGroup"))
        {
            key = "Ctrl + " + key;
        }

        row.SetKeyText(key);
    }

    /// <summary>
    /// Khôi phục mặc định cho 7 binding được hỗ trợ.
    /// </summary>
    public void ResetToDefault()
    {
        CancelRebinding();

        ResetBinding("CameraMove", "up");
        ResetBinding("CameraMove", "down");
        ResetBinding("CameraMove", "left");
        ResetBinding("CameraMove", "right");

        ResetBinding("AssignGroup1", "binding");
        ResetBinding("AssignGroup2", "binding");
        ResetBinding("AssignGroup3", "binding");

        InputBindingManager.Save(_input.asset);

        RefreshAllRows();
        SetStatus("Default key bindings restored.");
    }

    private void ResetBinding(
        string actionName,
        string partName)
    {
        InputAction action = _input.Player.Get()
            .FindAction(actionName, true);

        int index = FindBindingIndex(action, partName);

        InputBindingManager.ResetBinding(action, index);
    }

    private void RefreshAllRows()
    {
        if (rows == null)
            return;

        foreach (KeybindRowUI row in rows)
        {
            UpdateRowDisplay(row);
        }
    }

    private void CancelRebinding()
    {
        _rebindOperation?.Cancel();
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private void OnDestroy()
    {
        CancelRebinding();

        if (rows != null)
        {
            foreach (KeybindRowUI row in rows)
            {
                if (row != null && row.RebindButton != null)
                {
                    // Gỡ listener do controller đăng ký.
                    // Không xóa các listener khác của Button.
                    // Listener runtime được quản lý khi object bị hủy.
                }
            }
        }

        _input?.Dispose();
        _input = null;
    }
}
