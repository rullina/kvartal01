using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

public static class Finishes203 {
    // Build203 persists these asset references in the generated materials.
    public static void Apply(Material mat, SliceData.Surface s) {
#if UNITY_EDITOR
        string name;
        if(s.type=="wall") name="white_stucco";
        else if(s.type=="floor" && s.kind==1) name="linoleum_brown";
        else return;

        mat.mainTexture=Map(name,"diff");
        mat.SetTexture("_FinishNormal",Map(name,"nor_gl"));
        mat.SetTexture("_FinishRough",Map(name,"rough"));
        mat.EnableKeyword("FINISH_203");
#endif
    }

#if UNITY_EDITOR
    static Texture2D Map(string name,string channel) {
        string path="Assets/Finishes/"+name+"_"+channel+"_1k.jpg";
        var map=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!map) throw new InvalidDataException("Missing room finish: "+path);
        return map;
    }
#endif
}
