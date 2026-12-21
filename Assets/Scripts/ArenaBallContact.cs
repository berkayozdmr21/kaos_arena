using UnityEngine;

// Collision callbacks are delivered to the Rigidbody on the ball.
public sealed class ArenaBallContact : MonoBehaviour
{
    public ArenaGame owner;

    void OnCollisionEnter(Collision collision)
    {
        owner.BallImpact(collision);
    }
}
