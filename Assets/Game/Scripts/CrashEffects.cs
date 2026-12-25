using UnityEngine;

/// Sparks from metal contact and smoke from damaged cars. Two small shared particle systems.
public class CrashEffects : MonoBehaviour
{
    public Material sparkMaterial, smokeMaterial;
    ParticleSystem sparks, smoke;

    void Awake()
    {
        sparks = Make("Sparks", sparkMaterial, 150, 1); smoke = Make("Smoke", smokeMaterial, 60, -.05f);
        var grow = smoke.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .25f, 1, 1));
        var fade = smoke.colorOverLifetime; fade.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) });
        fade.color = g;
        var slow = smoke.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 1.5f; slow.dampen = .06f;
        var r = sparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .025f; r.lengthScale = 1;
    }

    ParticleSystem Make(string name, Material m, int max, float gravity)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false);
        var p = g.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = p.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.gravityModifier = gravity; main.playOnAwake = false; main.loop = true;
        var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
        var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        p.Play(); return p;
    }

    public void Burst(Vector3 at, Vector3 velocity, float power)
    {
        int n = (int)Mathf.Min(30, 5 + power * 3);
        for (int i = 0; i < n; i++)
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = velocity * .6f + new Vector3(Random.Range(-3.5f, 3.5f), Random.Range(0, 4f), Random.Range(-3.5f, 3.5f)),
                startLifetime = Random.Range(.25f, .7f), startSize = .035f, startColor = new Color(1, .75f, .35f)
            }, 1);
    }

    /// shade: 0 black to 1 pale grey.
    public void Puff(Vector3 at, Vector3 velocity, float shade) => smoke.Emit(new ParticleSystem.EmitParams
    {
        position = at + new Vector3(Random.Range(-.25f, .25f), 0, Random.Range(-.25f, .25f)), velocity = velocity * .45f + new Vector3(Random.Range(-.5f, .5f), Random.Range(1.1f, 2.1f), Random.Range(-.5f, .5f)),
        startLifetime = 1.6f, startSize = 2.2f, startColor = new Color(.5f * shade, .47f * shade, .43f * shade, .45f), rotation = Random.Range(0, 360f)
    }, 1);

    /// Sand thrown up by a wheel. Small and short-lived: large see-through areas are slow on a phone.
    public void Dust(Vector3 at, Vector3 velocity) => smoke.Emit(new ParticleSystem.EmitParams
    {
        position = at, velocity = velocity * .35f + new Vector3(Random.Range(-.8f, .8f), Random.Range(.5f, 1.6f), Random.Range(-.8f, .8f)),
        startLifetime = Random.Range(.5f, .9f), startSize = Random.Range(1, 1.7f), startColor = new Color(.66f, .5f, .32f, .6f), rotation = Random.Range(0, 360f)
    }, 1);

    public void Clear() { sparks.Clear(); smoke.Clear(); }
}
