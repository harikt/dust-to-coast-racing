using UnityEngine;

/// Poses one car model from its simulation: position on the ground, body lean, wheels.
public class CarView : MonoBehaviour
{
    public Transform body;
    [Tooltip("Front left, front right, rear left, rear right")] public Transform[] steerPivots, spinPivots;
    [Tooltip("Name in the start menu, and what it is good at")] public string title = "Car", about = "Fast on the road";
    public float wheelRadius = CarSim.WheelRadius, lean = 1;
    [Tooltip("Chase camera: height, distance behind, height it looks at")] public float eyeUp = 1.5f, eyeBack = 5.5f, lookUp = .92f;
    [Header("Driver's view, see Inside.cs in the editor folder. Empty: this vehicle has none.")] public GameObject inside; public Transform insideWheel; public Vector3 eye;
    [Tooltip("Outside parts that would block the driver's view")] public Renderer[] notInside;
    [Tooltip("Pitch of the engine sound")] public float voice = 1;
    [Tooltip("How it drives, see CarSim")] public float power = 360000, traction = 1, drag = 1, sandDrag = 1, sandGrip = 1, frail = 1;
    public readonly CarSim sim = new CarSim();
    float roll, pitch, rollV, pitchV, spin;

    void Awake() => Tune();
    public void Tune() { sim.power = power; sim.traction = traction; sim.drag = drag; sim.sandDrag = sandDrag; sim.sandGrip = sandGrip; sim.frail = frail; }

    public void Settle() { roll = pitch = rollV = pitchV = 0; Pose(0); }

    public void Pose(float dt)
    {
        float sn = Mathf.Sin(sim.h), cs = Mathf.Cos(sim.h);
        float H(float side, float fwd) => Track.Height(sim.x + sn * fwd + cs * side, sim.z + cs * fwd - sn * side);
        float fl = H(.98f, CarSim.LF), fr = H(-.98f, CarSim.LF), rl = H(.98f, -CarSim.LR), rr = H(-.98f, -CarSim.LR);
        float f = (fl + fr) / 2, b = (rl + rr) / 2;
        var forward = Track.ToUnity(sn, (f - b) / CarSim.L, cs);
        var right = Track.ToUnity(-cs, (fr + rr - fl - rl) / 2 / 1.96f, sn);
        transform.SetPositionAndRotation(Track.ToUnity(sim.x, (f + b) / 2 + .015f, sim.z), Quaternion.LookRotation(forward, Vector3.Cross(forward, right)));
        float shake = sim.dirt && dt > 0 ? (Random.value - .5f) * Mathf.Min(sim.Speed, 25) * .03f : 0;
        float bump = sim.dirt ? (Mathf.PerlinNoise(sim.x * .9f + 500, sim.z * .9f + 500) - .5f) * .12f * Mathf.Clamp01(sim.Speed / 15) : 0;
        if (sim.jolt > 0) { pitchV -= .35f * sim.jolt; rollV += (Random.value - .5f) * .8f * sim.jolt; sim.jolt = 0; }
        rollV += ((sim.ay * .0042f * lean - roll) * 130 - rollV * 13) * dt + shake; roll += rollV * dt;
        pitchV += ((-sim.ax * .0032f * lean - pitch) * 120 - pitchV * 12) * dt + shake * .5f; pitch += pitchV * dt;
        // Mirroring x flips the sign of turns about y and z, but not about x.
        body.localRotation = Quaternion.Euler(pitch * Mathf.Rad2Deg, 0, -roll * Mathf.Rad2Deg);
        body.localPosition = new Vector3(0, .012f - Mathf.Abs(pitch) * .2f + Mathf.Max(bump, -.03f), 0);
        spin = Mathf.Repeat(spin + sim.vx / wheelRadius * dt, Mathf.PI * 2);
        for (int i = 0; i < 4; i++)
        {
            spinPivots[i].localRotation = Quaternion.Euler(spin * Mathf.Rad2Deg, 0, 0);
            if (i < 2) steerPivots[i].localRotation = Quaternion.Euler(0, -sim.steer * Mathf.Rad2Deg, 0);
        }
    }
}
