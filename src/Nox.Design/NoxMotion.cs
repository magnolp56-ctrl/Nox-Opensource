using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;

namespace Nox.Design;

/// <summary>
/// Spring-inspirierte, performante Animationshelfer für Nox.
/// Respektiert Reduced Motion sowie Performance/Gaming-Modi.
/// </summary>
public static class NoxMotion
{
    public static void ApplyFadeSlideIn(UIElement element, bool enabled, double offsetY = 12, int durationMs = 220)
    {
        if (!enabled)
        {
            element.Opacity = 1;
            return;
        }

        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;

        ElementCompositionPreview.SetIsTranslationEnabled(element, true);

        ScalarKeyFrameAnimation opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.InsertKeyFrame(0f, 0f);
        opacityAnim.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)));
        opacityAnim.Duration = TimeSpan.FromMilliseconds(durationMs);

        Vector3KeyFrameAnimation offsetAnim = compositor.CreateVector3KeyFrameAnimation();
        offsetAnim.InsertKeyFrame(0f, new Vector3(0f, (float)offsetY, 0f));
        offsetAnim.InsertKeyFrame(1f, Vector3.Zero, compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f)));
        offsetAnim.Duration = TimeSpan.FromMilliseconds(durationMs + 40);

        visual.StartAnimation("Opacity", opacityAnim);
        visual.StartAnimation("Translation", offsetAnim);
    }

    public static void AnimateScale(UIElement element, float targetScale, bool enabled)
    {
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        if (element is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
        {
            visual.CenterPoint = new Vector3((float)(fe.ActualWidth / 2), (float)(fe.ActualHeight / 2), 0f);
        }

        if (!enabled)
        {
            visual.Scale = new Vector3(targetScale, targetScale, 1f);
            return;
        }

        Compositor compositor = visual.Compositor;
        SpringVector3NaturalMotionAnimation spring = compositor.CreateSpringVector3Animation();
        spring.FinalValue = new Vector3(targetScale, targetScale, 1f);
        spring.DampingRatio = 0.62f;
        spring.Period = TimeSpan.FromMilliseconds(38);
        visual.StartAnimation("Scale", spring);
    }

    public static DoubleAnimation CreateEaseOpacity(double to, int durationMs = 180) => new()
    {
        To = to,
        Duration = TimeSpan.FromMilliseconds(durationMs),
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };
}
