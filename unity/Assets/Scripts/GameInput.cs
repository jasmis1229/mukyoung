using UnityEngine;
using UnityEngine.InputSystem;

// 입력은 전부 여기서. 자동 플레이(AutoPlay)는 override 값으로 '실제 키 입력과 같은 경로'를 탄다.
public static class GameInput
{
    public static bool overrideOn;
    public static Vector2 oMove, oLook;
    public static bool oRun;
    // 한 번 누름 입력: 봇이 true로 두면 다음에 읽을 때 소비된다
    public static bool oAttack, oDodge, oQ, oE, oR, oInteract, oAdvance, oPause;

    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;
    static bool Take(ref bool b) { bool v = b; b = false; return v; }
    static bool Down(Key k) => K != null && K[k].wasPressedThisFrame;

    public static Vector2 Move()
    {
        if (overrideOn) return Vector2.ClampMagnitude(oMove, 1f);
        Vector2 v = Vector2.zero;
        if (K != null)
        {
            if (K.wKey.isPressed || K.upArrowKey.isPressed) v.y += 1;
            if (K.sKey.isPressed || K.downArrowKey.isPressed) v.y -= 1;
            if (K.dKey.isPressed) v.x += 1;
            if (K.aKey.isPressed) v.x -= 1;
        }
        var g = Gamepad.current; if (g != null && g.leftStick.ReadValue().sqrMagnitude > 0.04f) v = g.leftStick.ReadValue();
        return Vector2.ClampMagnitude(v, 1f);
    }

    public static bool Run()
    {
        if (overrideOn) return oRun;
        return (K != null && (K.leftShiftKey.isPressed || K.rightShiftKey.isPressed)) || (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed);
    }

    public static bool Locked => Cursor.lockState == CursorLockMode.Locked;

    public static bool Attack()
    {
        if (overrideOn) return Take(ref oAttack);
        return Down(Key.J) || (M != null && M.leftButton.wasPressedThisFrame && Locked) || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
    }
    public static bool Dodge()
    {
        if (overrideOn) return Take(ref oDodge);
        return Down(Key.Space) || (M != null && M.rightButton.wasPressedThisFrame && Locked) || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
    }
    public static bool SkillQ() { if (overrideOn) return Take(ref oQ); return Down(Key.Q) || (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame); }
    public static bool SkillE() { if (overrideOn) return Take(ref oE); return Down(Key.E) || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame); }
    public static bool SkillR() { if (overrideOn) return Take(ref oR); return Down(Key.R) || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame); }
    public static bool Interact() { if (overrideOn) return Take(ref oInteract); return Down(Key.F) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame); }
    // 대사 넘기기: F, Space, Enter, 마우스 왼쪽
    public static bool Advance()
    {
        if (overrideOn) return Take(ref oAdvance);
        return Down(Key.F) || Down(Key.Space) || Down(Key.Enter) || Down(Key.NumpadEnter) || (M != null && M.leftButton.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
    }
    public static bool Pause() { if (overrideOn) return Take(ref oPause); return Down(Key.Escape) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame); }

    // 시점(픽셀 단위 이동량)
    public static Vector2 Look()
    {
        if (overrideOn) { var l = oLook; oLook = Vector2.zero; return l; }
        Vector2 d = Vector2.zero;
        if (M != null && Locked) d += M.delta.ReadValue();
        if (K != null) { if (K.leftArrowKey.isPressed) d.x -= 6; if (K.rightArrowKey.isPressed) d.x += 6; }
        var g = Gamepad.current; if (g != null) d += g.rightStick.ReadValue() * 9f;
        return d;
    }
    public static float Zoom() { if (overrideOn || M == null) return 0; return M.scroll.ReadValue().y; }
    public static bool ClickToLock() { return !overrideOn && M != null && M.leftButton.wasPressedThisFrame; }

    public static void ClearOverrides()
    {
        oMove = oLook = Vector2.zero; oRun = false;
        oAttack = oDodge = oQ = oE = oR = oInteract = oAdvance = oPause = false;
    }
}
