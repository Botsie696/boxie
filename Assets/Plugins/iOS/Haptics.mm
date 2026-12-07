#import <UIKit/UIKit.h>

static UISelectionFeedbackGenerator *sSelection;
static UIImpactFeedbackGenerator *sLight;
static UIImpactFeedbackGenerator *sMedium;
static UINotificationFeedbackGenerator *sNotify;

extern "C" {
    void _HapticSelection(void)
    {
        if (!sSelection) sSelection = [[UISelectionFeedbackGenerator alloc] init];
        [sSelection selectionChanged];
        [sSelection prepare];
    }

    void _HapticLightImpact(void)
    {
        if (!sLight) sLight = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        [sLight impactOccurred];
        [sLight prepare];
    }

    void _HapticMediumImpact(void)
    {
        if (!sMedium) sMedium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        [sMedium impactOccurred];
        [sMedium prepare];
    }

    // the rare good moments (a level door cleared, a character won): the system's soft "success" double tap
    void _HapticSuccess(void)
    {
        if (!sNotify) sNotify = [[UINotificationFeedbackGenerator alloc] init];
        [sNotify notificationOccurred:UINotificationFeedbackTypeSuccess];
        [sNotify prepare];
    }
}
