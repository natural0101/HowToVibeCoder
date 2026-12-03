UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
var plants=HowToVibeCoder.Editor.Floor2PlantDiversityBuilder.Build();
var reception=HowToVibeCoder.Editor.Floor2TaxelleReceptionPreview.Preview("Assets/Models/Floor2_Taxelle/f2_taxelle_boucle_chair_CAD.glb");
return new {plants,reception};
