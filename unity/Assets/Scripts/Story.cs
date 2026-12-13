using System;
using System.Collections.Generic;
using UnityEngine;

// v0.9a: 의뢰·대사 데이터. Resources/Story/<이름>.json 을 JsonUtility로 읽는다(코드 수정 없이 내용 추가).
// 단계 종류(type):
//   say    — 시작하자마자 대사(lines)를 보여 주고 다음 단계로
//   goto   — (x,z) 반지름 r 안에 들어가면 완료
//   talk   — (x,z) 반지름 r 안에서 F(prompt 표시) → 완료
//   gate   — 이음문 gate번을 발견하면 완료
//   travel — 이음문 gate번으로 빠른 이동해서 도착하면 완료
//   clear  — 적 무리 pack(의뢰 전용 무리는 이 단계에서만 나옴)을 모두 처치하면 완료 (v0.9b)
//   end    — 마지막(목표 글만 표시)
// 완료하면 lines(있으면)를 보여 준 뒤 다음 단계. 대사의 {name}은 플레이어 이름.
[Serializable] public class StoryLine { public string w; public string t; }
[Serializable]
public class StoryStep
{
    public string id, type, obj, prompt, toast, toastSub, pack;
    public string harin;   // v0.9c 하린 위치: base(기지 의뢰판 옆) / port_down(크레인 옆에 쓰러짐) / hide(안 보임). 비우면 그대로
    public float x, z, r = 8f;
    public int gate = -1;
    public StoryLine[] lines;
}
[Serializable]
public class StoryData
{
    public string title;
    public StoryStep[] steps;

    public static StoryData Load(string name)
    {
        var ta = Resources.Load<TextAsset>("Story/" + name);
        if (!ta) { Debug.LogError("STORY_MISSING " + name); return null; }
        try
        {
            var d = JsonUtility.FromJson<StoryData>(ta.text);
            Debug.Log($"STORY_LOAD {name} steps={d.steps?.Length ?? 0}");
            return d;
        }
        catch (Exception e) { Debug.LogError("STORY_BAD " + name + " " + e.Message); return null; }
    }
}

// v0.9a: 오픈월드 세이브(JSON). 프롤로그 세이브(PlayerPrefs muk_cp)와 따로.
[Serializable]
public class WorldSave
{
    public int ver = 1;
    public string region = "dongnae";
    public int step;
    public float px, py, pz, yaw;
    public bool[] gates;
    public List<string> lootK = new List<string>();
    public List<int> lootV = new List<int>();
    public int lootN;
    public float playTime;
    public int money, potions = 2;   // v0.9c

    public static string PathOf => System.IO.Path.Combine(Application.persistentDataPath, "muk_world.json");
    public static bool Exists => System.IO.File.Exists(PathOf);
    public static WorldSave Read()
    {
        try { return Exists ? JsonUtility.FromJson<WorldSave>(System.IO.File.ReadAllText(PathOf)) : null; }
        catch (Exception e) { Debug.LogError("SAVE_BAD " + e.Message); return null; }
    }
    public void Write()
    {
        try
        {
            string tmp = PathOf + ".tmp";
            System.IO.File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
            if (System.IO.File.Exists(PathOf)) System.IO.File.Delete(PathOf);
            System.IO.File.Move(tmp, PathOf);   // 쓰다 끊겨도 이전 세이브가 남게
        }
        catch (Exception e) { Debug.LogError("SAVE_FAIL " + e.Message); }
    }
    public static void Delete() { try { if (Exists) System.IO.File.Delete(PathOf); } catch { } }
}
