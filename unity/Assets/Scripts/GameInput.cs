using UnityEngine;
using UnityEngine.InputSystem;

// 입력은 전부 여기서. 자동 플레이(AutoPlay)는 override 값으로 '실제 키 입력과 같은 경로'를 탄다.
public static class GameInput
{
    public static bool overrideOn;
    public static bool realKeys;   // 시험용(-aprealf): 봇이 켜져 있어도 넘기기·말 걸기는 실제 키보드(입력 시스템에 넣은 F키)로도 읽음
    public static Vector2 oMove, oLook;
    public static bool oRun;
    // 한 번 누름 입력: 봇이 true로 두면 다음에 읽을 때 소비된다
    public static bool oAttack, oDodge, oQ, oE, oR, oInteract, oAdvance, oPause, oMap, oPotion;
    public static int oDigit;   // v0.9a: 봇이 숫자 키(1~9)를 누름

    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;
    static bool Take(ref bool b) { bool v = b; b = false; return v; }
    static bool Down(Key k) => K != null && K[k].wasPressedThisFrame;
    // v0.7h: 대사를 넘긴 그 프레임엔 같은 키(F·Space·클릭)가 다른 행동으로 또 쓰이지 않게.
    // (마지막 대사를 F로 넘기면 같은 프레임에 '말 걸기'(F)가 다시 눌린 것으로 읽혀 할머니 대화가 끝없이 반복됐음)
    static int advFrame = -1;
    static bool Spent => Time.frameCount == advFrame;
    // 봇용 'F키 한 번': 넘기기+말 걸기를 같은 순간에. 실제 키처럼 그 프레임(봇이 먼저 돌았으면 다음 프레임)까지만 유효
    static int fFrame = -9;
    public static void PressInteract() { oInteract = true; fFrame = -9; }
    public static void PressF() { oAdvance = true; oInteract = true; fFrame = Time.frameCount; }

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
        if (Spent) return false;
        return Down(Key.J) || (M != null && M.leftButton.wasPressedThisFrame && Locked) || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
    }
    public static bool Dodge()
    {
        if (overrideOn) return Take(ref oDodge);
        if (Spent) return false;
        return Down(Key.Space) || (M != null && M.rightButton.wasPressedThisFrame && Locked) || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
    }
    public static bool SkillQ() { if (overrideOn) return Take(ref oQ); return Down(Key.Q) || (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame); }
    public static bool SkillE() { if (overrideOn) return Take(ref oE); return Down(Key.E) || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame); }
    public static bool SkillR() { if (overrideOn) return Take(ref oR); return Down(Key.R) || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame); }
    public static bool Interact() { if (overrideOn) { if (Spent || (fFrame >= 0 && Time.frameCount > fFrame + 1)) { oInteract = false; fFrame = -9; return false; } if (Take(ref oInteract)) return true; if (!realKeys) return false; } if (Spent) return false; return Down(Key.F) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame); }
    // 대사 넘기기: F, Space, Enter, 마우스 왼쪽
    public static bool Advance()
    {
        if (overrideOn) { bool o = Take(ref oAdvance); if (o) { advFrame = Time.frameCount; return true; } if (!realKeys) return false; }
        bool v = Down(Key.F) || Down(Key.Space) || Down(Key.Enter) || Down(Key.NumpadEnter) || (M != null && M.leftButton.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        if (v) advFrame = Time.frameCount;
        return v;
    }
    public static bool Pause() { if (overrideOn) return Take(ref oPause); return Down(Key.Escape) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame); }

    // v0.9a: 지도(M·Tab·패드 Select)와 숫자 키(빠른 이동 목록)
    public static bool Map() { if (overrideOn) return Take(ref oMap); return Down(Key.M) || Down(Key.Tab) || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame); }
    // v0.9c 회복약(H, 패드 D패드 위)
    public static bool Potion() { if (overrideOn) return Take(ref oPotion); return Down(Key.H) || (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame); }
    public static int Digit()
    {
        if (overrideOn) { int d = oDigit; oDigit = 0; return d; }
        if (K == null) return 0;
        for (int i = 1; i <= 9; i++) if (K[Key.Digit1 + (i - 1)].wasPressedThisFrame || K[Key.Numpad1 + (i - 1)].wasPressedThisFrame) return i;
        return 0;
    }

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
    public static bool ClickToLock() { return !overrideOn && !Spent && M != null && M.leftButton.wasPressedThisFrame; }

    public static void ClearOverrides()
    {
        oMove = oLook = Vector2.zero; oRun = false;
        oAttack = oDodge = oQ = oE = oR = oInteract = oAdvance = oPause = oMap = oPotion = false; oDigit = 0;
    }
}
