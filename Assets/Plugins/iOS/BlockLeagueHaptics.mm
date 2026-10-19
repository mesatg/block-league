// Minimal UIKit haptics bridge for IosHapticsService.
#import <UIKit/UIKit.h>

extern "C" {

void BlockLeagueHaptics_Light(void)
{
    UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    [g impactOccurred];
}

void BlockLeagueHaptics_Medium(void)
{
    UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    [g impactOccurred];
}

void BlockLeagueHaptics_Success(void)
{
    UINotificationFeedbackGenerator *g = [[UINotificationFeedbackGenerator alloc] init];
    [g notificationOccurred:UINotificationFeedbackTypeSuccess];
}

}
