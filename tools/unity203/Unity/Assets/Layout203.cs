using System;
using System.IO;
using UnityEngine;

// Changes are applied in Godot metres to a fresh in-memory copy of the export.
[Serializable] public class Layout203 {
    public float columnStep, boardTrim;
    public float[] rowShiftZ;

    void Move(string tag,float[] origin,float[] shape=null) {
        if((tag!="Desk" && tag!="Chair") || origin[0]<-5) return; // teacher
        float deskX=origin[0]-(tag=="Chair" ? .48f : 0);
        int column=Mathf.RoundToInt((deskX+4.5f)/1.35f);
        int row=origin[2]<8.5f?0:origin[2]<11?1:2;
        float dx=column*(columnStep-1.35f), dz=rowShiftZ[row];
        origin[0]+=dx; origin[2]+=dz;
        if(shape!=null) { shape[0]+=dx; shape[2]+=dz; }
    }

    public void Arrange(SliceData data) {
        foreach(var d in data.draws) Move(d.tag,d.pose);
        foreach(var b in data.boxes) Move(b.tag,b.bodyPose,b.pose);
    }

    // Only trim the near ends of the three boxes making up the frame, face and ledge.
    public void FitBoard(Mesh mesh) {
        var vertices=mesh.vertices;
        int count=0;
        for(int i=0;i<vertices.Length;i++) {
            Vector3 v=vertices[i];
            if(v.x< -7.61f || v.x> -7.44f || v.y<5.23f || v.y>6.57f) continue;
            if(Mathf.Abs(v.z+7.60f)<.001f || Mathf.Abs(v.z+7.66f)<.001f) {
                vertices[i].z-=boardTrim;
                count++;
            }
        }
        if(count!=36) throw new InvalidDataException("Unexpected blackboard geometry");
        mesh.vertices=vertices;
        mesh.RecalculateBounds();
    }

    public void FitLabel(TextMesh text) {
        if(Mathf.Abs(text.transform.position.x+7.535f)>.001f) return;
        text.name="BlackboardText";
        text.transform.position=new Vector3(-7.535f,5.90f,-(9.46f+boardTrim*.5f));
        var size=text.GetComponent<MeshRenderer>().bounds.size;
        if(size.z<=0 || size.y<=0) throw new InvalidDataException("Empty blackboard label");
        text.characterSize*=Mathf.Min(1,Mathf.Min((3.36f-boardTrim)/size.z,.98f/size.y));
    }
}
