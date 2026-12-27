using UnityEngine;

/// <summary>Local physics scenes are not advanced by the default Physics2D
/// simulation. Step only the surface scene, after actor FixedUpdate calls.</summary>
[DefaultExecutionOrder(500)]
public sealed class SurfacePhysicsStepper : MonoBehaviour
{
    private PhysicsScene2D physicsScene;

    public void Initialize(PhysicsScene2D scene) => physicsScene = scene;

    private void FixedUpdate()
    {
        if (physicsScene.IsValid() && !physicsScene.Equals(Physics2D.defaultPhysicsScene))
            physicsScene.Simulate(Time.fixedDeltaTime);
    }
}
