#import <UIKit/UIKit.h>

extern "C" UIViewController* UnityGetGLViewController();
extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

static void Report(int code, NSString* target)
{
    NSString* msg = [NSString stringWithFormat:@"%d|%@", code, target ?: @""];
    UnitySendMessage("NativeShareCallbackReceiver", "OnNativeResult", [msg UTF8String]);
}

static NSString* Str(const char* s) { return (s && s[0]) ? [NSString stringWithUTF8String:s] : @""; }

extern "C" int _OpenNativeShare_Share(const char* title, const char* subject, const char* text, const char* files,
                                      float anchorX, float anchorY)
{
    NSString* nsText = Str(text);
    NSString* nsSubject = Str(subject);
    NSString* nsFiles = Str(files);

    NSMutableArray* items = [NSMutableArray array];
    if (nsText.length > 0) [items addObject:nsText];
    if (nsFiles.length > 0)
    {
        for (NSString* path in [nsFiles componentsSeparatedByString:@"\n"])
        {
            if (path.length == 0) continue;
            [items addObject:[NSURL fileURLWithPath:path]];
        }
    }
    if (items.count == 0) return 0;

    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController* vc = UnityGetGLViewController();
        if (vc == nil) { Report(4, @""); return; }

        UIActivityViewController* share = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
        if (nsSubject.length > 0) [share setValue:nsSubject forKey:@"subject"];

        share.completionWithItemsHandler = ^(UIActivityType activityType, BOOL completed, NSArray* returned, NSError* error) {
            if (error != nil) Report(4, @"");
            else Report(completed ? 1 : 2, activityType ?: @"");
        };

        // iPad: must be a popover, otherwise iOS throws an exception.
        UIPopoverPresentationController* pop = share.popoverPresentationController;
        if (pop != nil)
        {
            CGRect b = vc.view.bounds;
            pop.sourceView = vc.view;
            if (anchorX >= 0 && anchorY >= 0)
            {
                pop.sourceRect = CGRectMake(anchorX * b.size.width, (1.0f - anchorY) * b.size.height, 1, 1);
            }
            else
            {
                pop.sourceRect = CGRectMake(CGRectGetMidX(b), CGRectGetMidY(b), 1, 1);
                pop.permittedArrowDirections = (UIPopoverArrowDirection)0;
            }
        }
        [vc presentViewController:share animated:YES completion:nil];
    });
    return 1;
}
