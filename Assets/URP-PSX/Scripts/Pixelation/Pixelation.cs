using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PSX
{
    public class Pixelation : VolumeComponent, IPostProcessComponent
    {
        //PIXELATION
        public FloatParameter widthPixelation = new FloatParameter(540f);
        public FloatParameter heightPixelation = new FloatParameter(304f);
        
        //COLOR PRECISION 
        public FloatParameter colorPrecision = new FloatParameter(24.0f);
        
        //INTERFACE REQUIREMENT 
        public bool IsActive() => active && widthPixelation.value < 1919f;
        public bool IsTileCompatible() => false;
    }
}