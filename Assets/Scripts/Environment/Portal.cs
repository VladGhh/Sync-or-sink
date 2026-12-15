using System.Collections.Generic;
using UnityEngine;

// trece cutii si iteme la perechea lui, playerii nu pot trece
public class Portal : MonoBehaviour
{
    public Portal other;                         // portalul pereche
    public Vector2 exitDirection = Vector2.right;  // in ce parte ies obiectele din portalul asta
    public float exitSpeed = 3f;
    public float cooldown = 0.5f;                // cat timp nu mai ia nimic dupa ce a scos ceva

    private Collider2D col;
    private float readyTime = 0f;
    private List<Collider2D> inside = new List<Collider2D>();

    void Awake()
    {
        col = GetComponent<Collider2D>();
    }

    // verificam mereu ce e in portal, nu doar la intrare, altfel ce intra in cooldown ramane blocat
    void FixedUpdate()
    {
        if (other == null || Time.time < readyTime) return;

        col.Overlap(inside);
        foreach (Collider2D item in inside)
        {
            if (item.GetComponent<Box>() == null && item.GetComponent<PickableItem>() == null) continue;
            if (other.Receive(item)) return;
        }
    }

    // pune obiectul langa portal, nu in el, ca sa nu intre imediat inapoi
    // intoarce false daca nu e loc la iesire, atunci obiectul asteapta
    private bool Receive(Collider2D item)
    {
        Bounds portal = col.bounds;
        Bounds b = item.bounds;
        Vector2 dir = exitDirection.normalized;

        Vector3 target = portal.center;
        target.x += dir.x * (portal.extents.x + b.extents.x + 0.2f);
        // la iesirile in lateral il punem la nivelul podelei ca sa nu intre in pamant
        if (Mathf.Abs(dir.y) < 0.1f) target.y = portal.min.y + b.extents.y + 0.05f;
        else target.y += dir.y * (portal.extents.y + b.extents.y + 0.2f);

        if (!IsFree(target, b.size * 0.9f, item)) return false;

        readyTime = Time.time + cooldown;
        Vector3 move = target - b.center;
        move.z = 0f;
        item.transform.position += move;

        Rigidbody2D rb = item.attachedRigidbody;
        if (rb != null) rb.linearVelocity = dir * exitSpeed;
        return true;
    }

    // doar cutiile si peretii blocheaza iesirea, playerii si itemele sunt impinse
    private bool IsFree(Vector2 center, Vector2 size, Collider2D item)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            if (hit == item || hit.isTrigger) continue;
            if (hit.GetComponent<PlayerController>() != null || hit.GetComponent<PickableItem>() != null) continue;
            return false;
        }
        return true;
    }

    // se vede in editor cu cine e legat si in ce parte scoate obiectele
    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(transform.position, exitDirection.normalized * 2f);
        Gizmos.color = Color.cyan;
        if (other != null) Gizmos.DrawLine(transform.position, other.transform.position);
    }
}
