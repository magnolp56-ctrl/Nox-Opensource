using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace Nox.Design;

/// <summary>
/// Motion Engine 2.0 Helfer für sanfte Fenster-Öffnen/Schließen-, Overlay-, Dock-Bounce- und Fokusübergänge.
/// </summary>
public static class NoxMotion2
{
    public static void AnimateWindowOpen(UIElement element, bool enabled)
    {
        if (!enabled)
        {
            element.Opacity = 1;
            return;
        }

        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor comp = visual.Compositor;
        if (element is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
        {
            visual.CenterPoint = new Vector3((float)(fe.ActualWidth / 2), (float)(fe.ActualHeight / 2), 0);
        }

        var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        var op = comp.CreateScalarKeyFrameAnimation();
        op.InsertKeyFrame(0f, 0f);
        op.InsertKeyFrame(1f, 1f, ease);
        op.Duration = TimeSpan.FromMilliseconds(190);

        var scale = comp.CreateVector3KeyFrameAnimation();
        scale.InsertKeyFrame(0f, new Vector3(0.95f, 0.95f, 1f));
        scale.InsertKeyFrame(1f, Vector3.One, ease);
        scale.Duration = TimeSpan.FromMilliseconds(220);

        visual.StartAnimation("Opacity", op);
        visual.StartAnimation("Scale", scale);
    }

    public static void AnimateOverlayPop(UIElement element, bool enabled)
    {
        if (!enabled)
        {
            element.Opacity = 1;
            return;
        }

        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor comp = visual.Compositor;
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        var op = comp.CreateScalarKeyFrameAnimation();
        op.InsertKeyFrame(0f, 0f);
        op.InsertKeyFrame(1f, 1f, ease);
        op.Duration = TimeSpan.FromMilliseconds(160);

        var tr = comp.CreateVector3KeyFrameAnimation();
        tr.InsertKeyFrame(0f, new Vector3(0f, -10f, 0f));
        tr.InsertKeyFrame(1f, Vector3.Zero, ease);
        tr.Duration = TimeSpan.FromMilliseconds(190);

        visual.StartAnimation("Opacity", op);
        visual.StartAnimation("Translation", tr);
    }

    public static void AnimateDockBounce(UIElement element, bool enabled)
    {
        if (!enabled) return;
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor comp = visual.Compositor;
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);

        var tr = comp.CreateVector3KeyFrameAnimation();
        tr.InsertKeyFrame(0f, Vector3.Zero);
        tr.InsertKeyFrame(0.38f, new Vector3(0f, -11f, 0f));
        tr.InsertKeyFrame(0.75f, new Vector3(0f, -2f, 0f));
        tr.InsertKeyFrame(1f, Vector3.Zero);
        tr.Duration = TimeSpan.FromMilliseconds(320);
        visual.StartAnimation("Translation", tr);
    }
}
