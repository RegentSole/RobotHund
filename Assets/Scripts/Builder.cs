using UnityEngine;

public class RoboDogBuilder : MonoBehaviour
{
    [Header("Размеры")]
    public float bodyWidth = 0.8f;
    public float bodyHeight = 0.3f;
    public float bodyLength = 1.2f;
    public float upperLegLen = 0.4f;
    public float lowerLegLen = 0.4f;
    public float footSize = 0.2f;

    [Header("Параметры ходьбы")]
    public float walkSpeed = 1.5f;

    private Rigidbody bodyRb;
    private Transform[] hips = new Transform[4];
    private Transform[] knees = new Transform[4];
    private Transform[] feet = new Transform[4];
    private string[] legNames = { "FL", "FR", "BL", "BR" };
    private Vector3[] hipOffsets = {
        new Vector3( 0.35f, -0.1f,  0.4f), // FL
        new Vector3(-0.35f, -0.1f,  0.4f), // FR
        new Vector3( 0.35f, -0.1f, -0.4f), // BL
        new Vector3(-0.35f, -0.1f, -0.4f)  // BR
    };

    void Start()
    {
        BuildRobot();
        AddWalkerScript();
    }

    void BuildRobot()
    {
        // 1. Тело
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "RobotBody";
        body.transform.SetParent(transform);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(bodyWidth, bodyHeight, bodyLength);
        bodyRb = body.AddComponent<Rigidbody>();
        bodyRb.mass = 20f;
        bodyRb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.GetComponent<Renderer>().material.color = Color.gray;

        // 2. Создаём ноги
        for (int i = 0; i < 4; i++)
        {
            // --- Бедро ---
            GameObject hip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hip.name = "Hip_" + legNames[i];
            hip.transform.SetParent(transform);
            hip.transform.localPosition = hipOffsets[i];
            hip.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            var hipRb = hip.AddComponent<Rigidbody>();
            hipRb.mass = 2f;
            var hipJoint = hip.AddComponent<HingeJoint>();
            hipJoint.connectedBody = bodyRb;
            hipJoint.axis = new Vector3(0, 0, 1);
            hipJoint.anchor = Vector3.zero;
            hipJoint.useLimits = true;
            JointLimits limits = new JointLimits();
            limits.min = -40f;
            limits.max = 40f;
            hipJoint.limits = limits;
            hip.GetComponent<Renderer>().material.color = new Color(0.3f, 0.3f, 0.3f);

            // --- Голень ---
            GameObject knee = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            knee.name = "Knee_" + legNames[i];
            knee.transform.SetParent(transform);
            knee.transform.localPosition = hipOffsets[i] + new Vector3(0, -upperLegLen, 0);
            knee.transform.localScale = new Vector3(0.2f, lowerLegLen, 0.2f);
            var kneeRb = knee.AddComponent<Rigidbody>();
            kneeRb.mass = 1.5f;
            var kneeJoint = knee.AddComponent<HingeJoint>();
            kneeJoint.connectedBody = hipRb;
            kneeJoint.axis = new Vector3(0, 0, 1);
            kneeJoint.anchor = new Vector3(0, -upperLegLen / 2, 0);
            kneeJoint.useLimits = true;
            limits.min = -90f;
            limits.max = 10f;
            kneeJoint.limits = limits;
            knee.GetComponent<Renderer>().material.color = new Color(0.2f, 0.2f, 0.2f);

            // --- Стопа ---
            GameObject foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foot.name = "Foot_" + legNames[i];
            foot.transform.SetParent(transform);
            foot.transform.localPosition = hipOffsets[i] + new Vector3(0, -upperLegLen - lowerLegLen, 0);
            foot.transform.localScale = new Vector3(footSize, footSize / 2, footSize * 1.5f);
            var footRb = foot.AddComponent<Rigidbody>();
            footRb.mass = 1f;
            var footJoint = foot.AddComponent<FixedJoint>();
            footJoint.connectedBody = kneeRb;
            foot.GetComponent<Renderer>().material.color = Color.black;

            // ✅ ИСПРАВЛЕНО: используем PhysicsMaterial вместо PhysicMaterial
            PhysicsMaterial frictionMat = new PhysicsMaterial("Friction");
            frictionMat.dynamicFriction = 0.8f;
            frictionMat.staticFriction = 0.8f;
            frictionMat.bounciness = 0f;
            foot.GetComponent<Collider>().material = frictionMat;

            hips[i] = hip.transform;
            knees[i] = knee.transform;
            feet[i] = foot.transform;
        }

        // Настройка слоёв (необязательно, но рекомендую)
        int robotLayer = LayerMask.NameToLayer("Robot");
        if (robotLayer != -1)
        {
            foreach (Transform child in transform)
            {
                child.gameObject.layer = robotLayer;
                foreach (Transform grand in child)
                    grand.gameObject.layer = robotLayer;
            }
        }
    }

    void AddWalkerScript()
    {
        var walker = gameObject.AddComponent<RoboDogSimpleWalker>();
        walker.speed = walkSpeed;
        walker.body = bodyRb;
        walker.feet = feet;
    }
}

// Простой контроллер движения
public class RoboDogSimpleWalker : MonoBehaviour
{
    public float speed = 1.5f;
    public Rigidbody body;
    public Transform[] feet;

    void FixedUpdate()
    {
        if (body == null) return;

        // Движение вперёд
        Vector3 targetVel = transform.forward * speed;
        Vector3 force = (targetVel - body.velocity) * body.mass * 5f;
        force.y = 0f;
        body.AddForce(force, ForceMode.Force);

        // Стабилизация высоты
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, 1f))
        {
            float heightError = 0.5f - (transform.position.y - hit.point.y);
            body.AddForce(Vector3.up * heightError * body.mass * 15f, ForceMode.Force);
        }

        // Гашение вращения
        body.AddTorque(-body.angularVelocity * 2f, ForceMode.Acceleration);
    }
}