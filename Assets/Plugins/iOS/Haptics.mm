// iOS haptics through the Taptic Engine (UIImpactFeedbackGenerator), called from HapticsService (C#).
// Short, crisp taps like modern iOS games, instead of Handheld.Vibrate's long notification buzz.
// The user can still turn them off in Settings > Sounds & Haptics > System Haptics.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *survivorGenerators[3];

static UIImpactFeedbackGenerator *SurvivorGenerator(int style)
{
    if (style < 0) style = 0;
    if (style > 2) style = 2;
    if (survivorGenerators[style] == nil)
    {
        UIImpactFeedbackStyle s = style == 0 ? UIImpactFeedbackStyleLight
                                : style == 1 ? UIImpactFeedbackStyleMedium
                                             : UIImpactFeedbackStyleHeavy;
        survivorGenerators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
    }
    return survivorGenerators[style];
}

extern "C"
{
    // Wakes the Taptic Engine so the next tap has no delay (call once at start).
    void Survivor_HapticsPrepare()
    {
        dispatch_async(dispatch_get_main_queue(), ^{
            for (int i = 0; i < 3; i++) [SurvivorGenerator(i) prepare];
        });
    }

    // One tap. intensity 0..1 picks light / medium / heavy, and on iOS 13+ also scales the tap inside that style.
    void Survivor_HapticsImpact(float intensity)
    {
        if (intensity <= 0.0f) return;
        if (intensity > 1.0f) intensity = 1.0f;
        int style = intensity < 0.34f ? 0 : intensity < 0.67f ? 1 : 2;
        dispatch_async(dispatch_get_main_queue(), ^{
            UIImpactFeedbackGenerator *g = SurvivorGenerator(style);
            if (@available(iOS 13.0, *))
            {
                // Within the style: 0.5..1 so even the weakest setting is still felt.
                float local = style == 0 ? intensity / 0.34f : style == 1 ? (intensity - 0.34f) / 0.33f : (intensity - 0.67f) / 0.33f;
                [g impactOccurredWithIntensity:0.5f + 0.5f * fminf(fmaxf(local, 0.0f), 1.0f)];
            }
            else
            {
                [g impactOccurred];
            }
            [g prepare]; // ready for the next one
        });
    }
}
