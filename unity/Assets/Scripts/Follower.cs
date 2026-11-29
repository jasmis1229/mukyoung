using UnityEngine;

// 작은 묵영: 주인공 옆 뒤쪽을 따라다닌다. 4족 걷기 클립 하나를 속도에 맞춰 재생 속도만 바꾼다.
public class Follower : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(-0.9f, 0f, -0.8f);
    public float maxSpeed = 10f;
    Animator anim; Vector3 vel;

    void Awake() { anim = GetComponentInChildren<Animator>(); }

    void Update()
    {
        if (!target) return;
        Vector3 goal = target.TransformPoint(offset); goal.y = target.position.y;
        Vector3 before = transform.position;
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref vel, 0.22f, maxSpeed);
        Vector3 moved = transform.position - before; moved.y = 0;
        float spd = moved.magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 face = spd > 0.2f ? moved : target.forward;
        if (face.sqrMagnitude > 1e-4f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized), 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (anim) anim.speed = Mathf.Lerp(0.15f, 1.6f, Mathf.Clamp01(spd / 5f));
    }
}
