#import <AppKit/AppKit.h>
#import <os/lock.h>
#include <stdint.h>

typedef struct {
    float pendingMagnification;
    float pointerScreenX;
    float pointerScreenY;
    float primaryScreenHeight;
    int32_t hasMagnify;
    int32_t lastScrollPrecise;
    double lastScrollTimestamp;
    double currentTimestamp;
} MacGraphTrackpadState;

static os_unfair_lock s_stateLock = OS_UNFAIR_LOCK_INIT;
static id s_eventMonitor = nil;
static float s_pendingMagnification = 0.0f;
static int32_t s_hasMagnify = 0;
static int32_t s_consumeMagnify = 0;
static int32_t s_lastScrollPrecise = -1;
static double s_lastScrollTimestamp = 0.0;

static float GetPrimaryScreenHeight(void) {
    NSArray<NSScreen *> *screens = [NSScreen screens];
    if (screens == nil || [screens count] == 0) {
        return 0.0f;
    }

    NSScreen *primary = [screens objectAtIndex:0];
    return (float)primary.frame.size.height;
}

int32_t MacGraphTrackpad_Install(void) {
    @autoreleasepool {
        if (s_eventMonitor != nil) {
            return 1;
        }

        NSEventMask mask = NSEventMaskMagnify | NSEventMaskScrollWheel;
        s_eventMonitor = [NSEvent addLocalMonitorForEventsMatchingMask:mask
                                                               handler:^NSEvent *(NSEvent *event) {
            if (event == nil) {
                return event;
            }

            NSEventType type = [event type];
            os_unfair_lock_lock(&s_stateLock);

            if (type == NSEventTypeMagnify) {
                if (s_consumeMagnify != 0) {
                    s_pendingMagnification += (float)[event magnification];
                    s_hasMagnify = 1;
                    os_unfair_lock_unlock(&s_stateLock);
                    return nil;
                }
            } else if (type == NSEventTypeScrollWheel) {
                s_lastScrollPrecise = [event hasPreciseScrollingDeltas] ? 1 : 0;
                s_lastScrollTimestamp = [event timestamp];
            }

            os_unfair_lock_unlock(&s_stateLock);
            return event;
        }];

        return s_eventMonitor != nil ? 1 : 0;
    }
}

void MacGraphTrackpad_Uninstall(void) {
    @autoreleasepool {
        if (s_eventMonitor != nil) {
            [NSEvent removeMonitor:s_eventMonitor];
            s_eventMonitor = nil;
        }

        os_unfair_lock_lock(&s_stateLock);
        s_pendingMagnification = 0.0f;
        s_hasMagnify = 0;
        s_consumeMagnify = 0;
        s_lastScrollPrecise = -1;
        s_lastScrollTimestamp = 0.0;
        os_unfair_lock_unlock(&s_stateLock);
    }
}

void MacGraphTrackpad_SetConsumeMagnify(int32_t consume) {
    os_unfair_lock_lock(&s_stateLock);
    s_consumeMagnify = consume != 0 ? 1 : 0;
    if (s_consumeMagnify == 0) {
        s_pendingMagnification = 0.0f;
        s_hasMagnify = 0;
    }
    os_unfair_lock_unlock(&s_stateLock);
}

void MacGraphTrackpad_Poll(MacGraphTrackpadState *outState) {
    if (outState == NULL) {
        return;
    }

    @autoreleasepool {
        NSPoint mouseLocation = [NSEvent mouseLocation];
        float primaryHeight = GetPrimaryScreenHeight();
        double uptime = [[NSProcessInfo processInfo] systemUptime];

        os_unfair_lock_lock(&s_stateLock);
        outState->pendingMagnification = s_pendingMagnification;
        outState->hasMagnify = s_hasMagnify;
        outState->lastScrollPrecise = s_lastScrollPrecise;
        outState->lastScrollTimestamp = s_lastScrollTimestamp;
        s_pendingMagnification = 0.0f;
        s_hasMagnify = 0;
        os_unfair_lock_unlock(&s_stateLock);

        outState->pointerScreenX = (float)mouseLocation.x;
        outState->pointerScreenY = (float)mouseLocation.y;
        outState->primaryScreenHeight = primaryHeight;
        outState->currentTimestamp = uptime;
    }
}

int32_t MacGraphTrackpad_IsLastScrollPrecise(double maxAgeSeconds) {
    double uptime = [[NSProcessInfo processInfo] systemUptime];

    os_unfair_lock_lock(&s_stateLock);
    int32_t precise = s_lastScrollPrecise;
    double timestamp = s_lastScrollTimestamp;
    os_unfair_lock_unlock(&s_stateLock);

    if (precise < 0 || timestamp <= 0.0) {
        return -1;
    }

    double age = uptime - timestamp;
    if (age < -0.5 || age > maxAgeSeconds) {
        return -1;
    }

    return precise;
}
