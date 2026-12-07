#import <Foundation/Foundation.h>

// Device heat for the adaptive quality guard (MobilePerf315/DeviceThermal.cs):
// NSProcessInfoThermalState 0 nominal, 1 fair, 2 serious, 3 critical.
extern "C" {
    int _BloopThermalState(void)
    {
        return (int)[[NSProcessInfo processInfo] thermalState];
    }
}
