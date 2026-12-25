using UnityEngine;

/// Tail lights that brighten when braking, and small exhaust flames on the player's car.
public class CarGlow : MonoBehaviour
{
    public CarView view; public Renderer lamps; public Material normal, braking;
    [Tooltip("Only on the player's car")] public Transform flame;
    bool lit; float gas, pop;

    void LateUpdate()
    {
        var s = view.sim; bool on = s.brake > .1f && !s.backing;
        if (on != lit) { lit = on; lamps.sharedMaterial = on ? braking : normal; }
        if (!flame) return;
        // A short burst when the gas is released, a small flicker while it is held.
        if (gas > .7f && s.gas < .2f && s.vx > 15) pop = 1;
        gas = s.gas; pop = Mathf.MoveTowards(pop, 0, Time.deltaTime * 4);
        float k = Mathf.Max(pop, s.gas * .55f) * (.7f + .3f * Mathf.PerlinNoise(Time.time * 22, 0));
        bool show = k > .05f; if (flame.gameObject.activeSelf != show) flame.gameObject.SetActive(show);
        if (show) flame.localScale = new Vector3(1, 1, k);
    }
}
