// macOS native part of Open Native Share. Built into OpenNativeShare.bundle (see build_macos.sh).
#import <Cocoa/Cocoa.h>

typedef void (*ResultCallback)(int code, const char* target);
static ResultCallback g_callback = NULL;
static NSString* g_text = nil;      // text offered by the native "Copy" entry
static BOOL g_showCopy = NO;

static void Report(int code, NSString* target)
{
    if (g_callback) g_callback(code, target ? [target UTF8String] : "");
}

@interface ONSDelegate : NSObject <NSSharingServicePickerDelegate, NSSharingServiceDelegate>
@end

@implementation ONSDelegate
- (void)sharingServicePicker:(NSSharingServicePicker*)picker didChooseSharingService:(NSSharingService*)service
{
    if (service == nil) Report(2, nil); // dismissed
}
- (id<NSSharingServiceDelegate>)sharingServicePicker:(NSSharingServicePicker*)picker delegateForSharingService:(NSSharingService*)service
{
    return self;
}
- (NSArray<NSSharingService*>*)sharingServicePicker:(NSSharingServicePicker*)picker
                           sharingServicesForItems:(NSArray*)items
                           proposedSharingServices:(NSArray<NSSharingService*>*)proposed
{
    NSMutableArray* result = [proposed mutableCopy];
    NSString* text = g_text;
    if (g_showCopy && text.length > 0)
    {
        NSSharingService* copy = [[NSSharingService alloc] initWithTitle:@"Copy"
                                                                   image:[NSImage imageNamed:NSImageNameMultipleDocuments]
                                                          alternateImage:nil
                                                                 handler:^{
            NSPasteboard* pb = [NSPasteboard generalPasteboard];
            [pb clearContents];
            [pb setString:text forType:NSPasteboardTypeString];
            Report(1, @"Copy");
        }];
        [result insertObject:copy atIndex:0];
    }
    return result;
}
- (void)sharingService:(NSSharingService*)service didShareItems:(NSArray*)items { Report(1, service.title); }
- (void)sharingService:(NSSharingService*)service didFailToShareItems:(NSArray*)items error:(NSError*)error { Report(2, service.title); }
@end

static NSSharingServicePicker* g_picker = nil;
static ONSDelegate* g_delegate = nil;

static NSString* Str(const char* s) { return (s && s[0]) ? [NSString stringWithUTF8String:s] : @""; }

extern "C" __attribute__((visibility("default"))) int OpenNativeShare_IsSupported(void) { return 1; }

extern "C" __attribute__((visibility("default")))
int OpenNativeShare_Share(const char* title, const char* text, const char* files, float anchorX, float anchorY, int showCopy, ResultCallback cb)
{
    g_callback = cb;
    NSString* nsText = Str(text);
    NSString* nsFiles = Str(files);
    g_text = nsText;
    g_showCopy = showCopy != 0;

    NSMutableArray* items = [NSMutableArray array];
    if (nsText.length > 0) [items addObject:nsText];
    for (NSString* path in [nsFiles componentsSeparatedByString:@"\n"])
    {
        if (path.length == 0) continue;
        [items addObject:[NSURL fileURLWithPath:path]];
    }
    if (items.count == 0) return 0;

    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow* w = NSApp.keyWindow ?: NSApp.mainWindow ?: NSApp.windows.firstObject;
        NSView* v = w.contentView;
        if (v == nil) { Report(4, nil); return; }

        if (g_delegate == nil) g_delegate = [ONSDelegate new];
        g_picker = [[NSSharingServicePicker alloc] initWithItems:items];
        g_picker.delegate = g_delegate;

        NSRect b = v.bounds;
        NSRect r = (anchorX >= 0 && anchorY >= 0)
            ? NSMakeRect(anchorX * b.size.width, anchorY * b.size.height, 1, 1)
            : NSMakeRect(NSMidX(b), NSMidY(b), 1, 1);
        [g_picker showRelativeToRect:r ofView:v preferredEdge:NSRectEdgeMinY];
    });
    return 1;
}
