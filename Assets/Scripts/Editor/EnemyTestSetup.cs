using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyTestSetup
{
    private const string MissionName = "MissionState";
    private const string EnemyName = "Enemy_Red";
    private const string PickupName = "ShipPart";

    [MenuItem("Tools/Set Up Enemy And Pickup")]
    public static void SetUp()
    {
        if (!PlayerSetup.SetUpAndReport())
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == MissionName || root.name == EnemyName || root.name == PickupName)
            {
                Object.DestroyImmediate(root);
            }
        }

        new GameObject(MissionName).AddComponent<MissionState>();
        CreateEnemy(EnemyName, new Vector3(0f, 0f, 6f));
        CreatePickup(PickupName, new Vector3(-7f, 0f, 7f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("Red enemy, ship part and MissionState added to TestRoom. Press Play to test.");
    }

    public static GameObject CreateEnemy(string name, Vector3 position)
    {
        GameObject enemy = new GameObject(name);
        enemy.transform.position = position;
        enemy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        CapsuleCollider collider = enemy.AddComponent<CapsuleCollider>();
        collider.height = 2f;
        collider.radius = 0.5f;
        collider.center = new Vector3(0f, 1f, 0f);

        Rigidbody body = enemy.AddComponent<Rigidbody>();
        body.mass = 1f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        visual.transform.SetParent(enemy.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer bodyRenderer = visual.GetComponent<Renderer>();
        bodyRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("EnemyRed", new Color(0.85f, 0.1f, 0.1f), bodyRenderer);

        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Face";
        face.transform.SetParent(enemy.transform, false);
        face.transform.localPosition = new Vector3(0f, 1.5f, 0.45f);
        face.transform.localScale = new Vector3(0.6f, 0.15f, 0.15f);
        Object.DestroyImmediate(face.GetComponent<Collider>());
        Renderer faceRenderer = face.GetComponent<Renderer>();
        faceRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("EnemyFaceBlack", new Color(0.05f, 0.05f, 0.05f), faceRenderer);

        enemy.AddComponent<EnemyChaser>();
        EnemyHealth health = enemy.AddComponent<EnemyHealth>();
        SerializedObject healthSerialized = new SerializedObject(health);
        healthSerialized.FindProperty("popColorSource").objectReferenceValue = bodyRenderer;
        healthSerialized.ApplyModifiedPropertiesWithoutUndo();
        enemy.AddComponent<EnemyContactDamage>();
        return enemy;
    }

    public static ShipPartPickup CreatePickup(string name, Vector3 position)
    {
        GameObject pickup = new GameObject(name);
        pickup.transform.position = position;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.transform.SetParent(pickup.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        visual.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
        visual.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer renderer = visual.GetComponent<Renderer>();
        renderer.sharedMaterial = GreyboxMaterials.GetOrCreate("ShipPartYellow", new Color(1f, 0.85f, 0.1f), renderer);

        ShipPartPickup component = pickup.AddComponent<ShipPartPickup>();
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty("visual").objectReferenceValue = visual.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return component;
    }
}
