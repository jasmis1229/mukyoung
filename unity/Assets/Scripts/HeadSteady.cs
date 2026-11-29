using UnityEngine;

// v0.7d: 빙의체 목·머리 고정.
// 빙의체 대기(Mixamo idle) 동작은 고개를 옆으로 돌리고 기울이는데, 머리(가면+갈기)가 크고 목뼈보다 앞에 붙어 있어서
// 조금만 돌아가도 "목이 꺾이고 머리가 떠 보이는" 모습이 됨. 애니메이션이 끝난 뒤(LateUpdate) 목·머리 뼈의 회전을
// 모델 기본(바인드) 자세 쪽으로 되돌려, 머리가 항상 가슴이 향한 쪽(정면)을 보게 한다. 몸통·팔·다리 동작은 그대로.
[DefaultExecutionOrder(100)]
public class HeadSteady : MonoBehaviour
{
    [Range(0, 1)] public float neckWeight = 1f;
    [Range(0, 1)] public float headWeight = 1f;
    Transform neck, head;
    Quaternion neckRest, headRest;

    void Awake()
    {
        var a = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        if (!a || !a.isHuman) { enabled = false; return; }
        neck = a.GetBoneTransform(HumanBodyBones.Neck);
        head = a.GetBoneTransform(HumanBodyBones.Head);
        // 씬에 저장된 모델은 바인드 자세(머리가 정면) 그대로라 지금 값이 기준 자세
        if (neck) neckRest = neck.localRotation;
        if (head) headRest = head.localRotation;
        Debug.Log($"HEADSTEADY neck={(neck ? neck.name : "-")} head={(head ? head.name : "-")}");
    }

    void LateUpdate()
    {
        if (neck) neck.localRotation = Quaternion.Slerp(neck.localRotation, neckRest, neckWeight);
        if (head) head.localRotation = Quaternion.Slerp(head.localRotation, headRest, headWeight);
    }
}
