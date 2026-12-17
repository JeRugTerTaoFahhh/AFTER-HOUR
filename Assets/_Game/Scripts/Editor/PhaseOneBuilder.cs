using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace AfterHours.Editor
{
    public static class PhaseOneBuilder
    {
        static Material wall, floor, wood, dark;
        [MenuItem("AFTER HOURS/Build Phase 1 Vertical Slice")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("AFTER HOURS", "Stop Play Mode first.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const string root = "Assets/_Game";
            System.IO.Directory.CreateDirectory(root + "/Scenes");
            System.IO.Directory.CreateDirectory(root + "/Materials");
            wall = Mat("Wall", new Color(.63f,.65f,.6f)); floor = Mat("Floor", new Color(.24f,.27f,.25f));
            wood = Mat("Desk", new Color(.32f,.19f,.1f)); dark = Mat("Ghost", new Color(.06f,.06f,.07f));
            // Concept greybox: 30m corridor + 16 x 6.3m office; not a surveyed floor plan.
            Box("Corridor floor", new Vector3(0,-.1f,0), new Vector3(30,.2f,4.5f), floor);
            Box("Office floor", new Vector3(0,-.1f,5.4f), new Vector3(16,.2f,6.3f), floor);
            Box("Corridor south wall", new Vector3(0,1.55f,-2.35f), new Vector3(30,3.1f,.2f), wall);
            Box("Office back wall", new Vector3(0,1.55f,8.65f), new Vector3(16.2f,3.1f,.2f), wall);
            foreach (int side in new[]{-1,1})
            {
                Box("Corridor end wall", new Vector3(side*15.1f,1.55f,0), new Vector3(.2f,3.1f,4.7f), wall);
                Box("Office side wall", new Vector3(side*8.1f,1.55f,5.4f), new Vector3(.2f,3.1f,6.5f), wall);
                Box("Corridor wall", new Vector3(side*11.55f,1.55f,2.35f), new Vector3(7.1f,3.1f,.2f), wall);
                Box("Office entrance wall", new Vector3(side*4.5f,1.55f,2.35f), new Vector3(7,3.1f,.2f), wall);
            }
            Box("Door lintel", new Vector3(0,2.7f,2.35f), new Vector3(2, .8f,.2f), wall);
            Box("Corridor ceiling", new Vector3(0,3.2f,0), new Vector3(30,.2f,4.5f), wall);
            Box("Office ceiling", new Vector3(0,3.2f,5.4f), new Vector3(16,.2f,6.3f), wall);
            var hinge = new GameObject("Office door hinge").transform; hinge.position = new Vector3(-1,0,2.35f);
            var door = Box("Office door (E)", new Vector3(0,1.075f,2.35f), new Vector3(1.9f,2.15f,.12f), wood);
            door.transform.SetParent(hinge,true);
            var interaction = door.AddComponent<SliceInteractable>(); interaction.kind = SliceInteractable.Kind.Door; interaction.hinge = hinge;
            var obstacle = door.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box; obstacle.size = Vector3.one; obstacle.carving = true;
            // Keep dynamic door out of the static navigation bake.
            var modifier = door.AddComponent<NavMeshModifier>(); modifier.ignoreFromBuild = true;
            var desk = Box("Hiding desk (E)", new Vector3(3,1.05f,6), new Vector3(2.6f,.16f,1.5f), wood);
            foreach (float x in new[]{1.85f,4.15f}) foreach(float z in new[]{5.4f,6.6f}) Box("Desk leg", new Vector3(x,.5f,z), new Vector3(.12f,1,.12f), wood);
            var hiding = desk.AddComponent<SliceInteractable>(); hiding.kind = SliceInteractable.Kind.Hide; hiding.hidePoint = Point("Hide point",new Vector3(3,0,6));
            var note = Box("Missing student records (E)", new Vector3(3,1.15f,5.7f), new Vector3(.6f,.04f,.4f), Mat("Paper",Color.white)); note.AddComponent<SliceInteractable>().kind = SliceInteractable.Kind.Document;
            var exit = Box("Corridor exit (E)",new Vector3(-13,1, -2.18f),new Vector3(1.5f,2,.12f),Mat("Exit",new Color(.1f,.45f,.25f))); exit.AddComponent<SliceInteractable>().kind = SliceInteractable.Kind.Exit;
            foreach(float x in new[]{-12f,-6f,0f,6f,12f}) Lamp(new Vector3(x,2.85f,0),.8f);
            Lamp(new Vector3(0,2.8f,5.5f), .65f); Lamp(new Vector3(5,2.8f,6),.5f);
            RenderSettings.ambientLight = new Color(.045f,.05f,.065f);
            var nav = new GameObject("Navigation").AddComponent<NavMeshSurface>(); nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders; nav.BuildNavMesh();
            if (nav.navMeshData != null) AssetDatabase.CreateAsset(nav.navMeshData, AssetDatabase.GenerateUniqueAssetPath(root + "/Scenes/Phase1_NavMesh.asset"));
            var playerObject = new GameObject("Player"); playerObject.transform.position = new Vector3(-5,.05f,0); playerObject.AddComponent<CharacterController>();
            var player = playerObject.AddComponent<SlicePlayer>();
            var cameraObject = new GameObject("Player camera"); cameraObject.tag = "MainCamera"; cameraObject.transform.SetParent(playerObject.transform,false); cameraObject.transform.localPosition = Vector3.up*1.65f;
            player.view = cameraObject.AddComponent<Camera>(); player.view.nearClipPlane = .05f; cameraObject.AddComponent<AudioListener>();
            var lightObject = new GameObject("Phone flashlight"); lightObject.transform.SetParent(cameraObject.transform,false); player.flashlight = lightObject.AddComponent<Light>(); player.flashlight.type = LightType.Spot; player.flashlight.range = 18; player.flashlight.spotAngle = 55; player.flashlight.intensity = 5; player.flashlight.shadows = LightShadows.Soft;
            var ghostObject = new GameObject("Professor placeholder"); ghostObject.transform.position = new Vector3(11,0,0);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Professor body"; body.transform.SetParent(ghostObject.transform,false); body.transform.localPosition = Vector3.up*.95f; body.transform.localScale = new Vector3(.55f,.95f,.55f); body.GetComponent<Renderer>().sharedMaterial = dark;
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var agent = ghostObject.AddComponent<NavMeshAgent>(); agent.radius = .3f; agent.height = 1.8f; agent.stoppingDistance = .35f;
            var ghost = ghostObject.AddComponent<SliceGhost>(); ghost.officePoint = Point("Office inspection",new Vector3(0,0,6)); ghost.departurePoint = Point("Ghost departure",new Vector3(13,0,0)); ghost.patrolPoints = new[]{ Point("Inspection route A",new Vector3(0,0,4)),Point("Inspection route B",new Vector3(5,0,4)) };
            var session = new GameObject("Phase 1 Session").AddComponent<SliceSession>(); session.player = player; session.ghost = ghost; session.microphone = session.gameObject.AddComponent<SliceMicrophone>();
            string path = AssetDatabase.GenerateUniqueAssetPath(root + "/Scenes/Phase1_VerticalSlice.unity");
            EditorSceneManager.SaveScene(scene,path);
            var builds = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes); builds.Add(new EditorBuildSettingsScene(path,true)); EditorBuildSettings.scenes = builds.ToArray();
            AssetDatabase.SaveAssets(); Selection.activeGameObject = playerObject;
            EditorUtility.DisplayDialog("AFTER HOURS", "Phase 1 scene created. Press Play.\nWASD / Mouse / E / F / Ctrl / Shift\nRead the paper on the desk, hide, then leave via the green exit.\nMicrophone starts OFF. M enables calibration; V simulates noise.","OK");
        }
        static Transform Point(string name,Vector3 position) { var t = new GameObject(name).transform; t.position = position; return t; }
        static GameObject Box(string name,Vector3 position,Vector3 scale,Material material) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.transform.position = position; o.transform.localScale = scale; o.GetComponent<Renderer>().sharedMaterial = material; return o; }
        static Material Mat(string name,Color color) { string p = "Assets/_Game/Materials/Phase1_"+name+".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if(m != null) return m; m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.color = color; AssetDatabase.CreateAsset(m,p); return m; }
        static void Lamp(Vector3 position,float intensity) { var o = new GameObject("Ceiling light"); o.transform.position = position; var l=o.AddComponent<Light>(); l.type=LightType.Point; l.range=8; l.intensity=intensity; l.color=new Color(.85f,.91f,1); }
    }
}
