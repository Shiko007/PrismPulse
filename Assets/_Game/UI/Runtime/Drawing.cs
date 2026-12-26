using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>Base of everything that is drawn with vectors in the USS text colour. It never catches touches.</summary>
    public abstract class Drawing : VisualElement
    {
        protected Drawing()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        protected abstract void Draw(MeshGenerationContext context);
    }
}
