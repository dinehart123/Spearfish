using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Diving weights that were dropped ([G] in the water). They sink to the sea floor and wait there: swim close and press [E] to
/// put them back on. If you leave them they are lost after a while (you would have to buy new ones).
/// Created by PlayerGear.
/// </summary>
public class DroppedWeights : MonoBehaviour
{
    public float sinkSpeed = 2.2f;
    public float pickupRange = 2.5f;
    public float lifetime = 900f;

    PlayerGear gear;
    string itemId;
    bool landed;
    float born;
    Transform player;
    static Material material;

    public static DroppedWeights Spawn(Vector3 at, PlayerGear gear, string itemId)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Dropped Weights";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        go.transform.localScale = new Vector3(0.30f, 0.10f, 0.18f);
        var r = go.GetComponent<Renderer>();
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "Dropped Weights" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.14f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.12f, 0.12f, 0.14f));
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.2f);
        }
        r.sharedMaterial = material;
        var w = go.AddComponent<DroppedWeights>();
        w.gear = gear;
        w.itemId = itemId;
        w.player = gear.transform;
        w.born = Time.time;
        return w;
    }

    void Update()
    {
        if (Time.time - born > lifetime) { Destroy(gameObject); return; }

        if (!landed)
        {
            float step = sinkSpeed * Time.deltaTime;
            if (Physics.Raycast(transform.position + Vector3.up * 0.05f, Vector3.down, out var hit, step + 0.1f, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(player))
            {
                transform.position = hit.point + Vector3.up * 0.06f;
                landed = true;
            }
            else transform.position += Vector3.down * step;
        }

        if (gear == null || player == null) return;
        var kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && !GameMenu.IsOpen && !Marketplace.IsOpen && Cursor.lockState == CursorLockMode.Locked
            && Near())
        {
            gear.Restore(itemId);
            Destroy(gameObject);
        }
    }

    bool Near() => gear != null && (player.position - transform.position).sqrMagnitude <= pickupRange * pickupRange;

    void OnGUI()
    {
        if (GameMenu.IsOpen || Marketplace.IsOpen || !Near()) return;
        CatchHud.Box("[E]  Put weights back on", new Vector2(0.5f, 0.62f), 0.028f, TextAnchor.MiddleCenter, Color.white);
    }
}
