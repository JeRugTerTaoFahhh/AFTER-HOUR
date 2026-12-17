using UnityEngine;
namespace AfterHours
{
    public sealed class UniversityTube : MonoBehaviour
    {
        public Light source;
        public Renderer tube;
        public Material onMaterial, offMaterial;
        float baseline, previous=-1;
        MaterialPropertyBlock properties;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        void Awake(){baseline=source?Mathf.Max(.01f,source.intensity):1;properties=new MaterialPropertyBlock();}
        void LateUpdate(){
            float level=source && source.isActiveAndEnabled ? Mathf.Clamp01(source.intensity/baseline):0;
            if(Mathf.Abs(level-previous)<.002f)return;
            bool on=level>.008f;
            if(previous<0 || on!=(previous>.008f))tube.sharedMaterial=on?onMaterial:offMaterial;
            tube.GetPropertyBlock(properties);
            properties.SetColor(Emission,on?onMaterial.GetColor(Emission)*level:Color.black);
            tube.SetPropertyBlock(properties);
            previous=level;
        }
    }
}