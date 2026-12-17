using UnityEngine;
namespace AfterHours
{
    [ExecuteAlways]
    public sealed class UniversitySigns : MonoBehaviour
    {
        public TextMesh[] signs;
        void OnEnable(){Font.textureRebuilt+=Refresh;Refresh(null);}
        void OnDisable(){Font.textureRebuilt-=Refresh;}
        void Start(){Refresh(null);}
        void Refresh(Font changed){
            if(signs==null)return;
            var properties=new MaterialPropertyBlock();
            foreach(var sign in signs){
                if(!sign || !sign.font || (changed && sign.font!=changed))continue;
                var renderer=sign.GetComponent<Renderer>();
                renderer.GetPropertyBlock(properties);
                properties.SetTexture("_MainTex",sign.font.material.mainTexture);
                renderer.SetPropertyBlock(properties);
            }
        }
    }
}