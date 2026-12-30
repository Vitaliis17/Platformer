using UnityEngine;

public struct CableMovementFrame
{
    public ICable Cable;
    public Vector2 Mount;
    public Vector2 DriveVelocity;
    public Vector2 BodyVelocity;
    public Vector2 GravityDelta;
    public float HorizontalInput;
    public float JumpSpeed;
    public float DeltaTime;
    public bool Grounded;
    public bool OnLadder;
}
