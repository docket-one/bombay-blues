#import <AVFoundation/AVFoundation.h>
#import <UIKit/UIKit.h>
#include <atomic>
extern UIViewController *UnityGetGLViewController(void);
static AVAssetWriter *writer;
static AVAssetWriterInput *video;
static AVAssetWriterInputPixelBufferAdaptor *pool;
static int width, height;
static CFTimeInterval first;
static std::atomic<int> outcome(0);

extern "C" int64_t BBSnapFree(const char *path) {
    return [[NSFileManager.defaultManager attributesOfFileSystemForPath:
        [NSString stringWithUTF8String:path] error:nil][NSFileSystemFreeSize] longLongValue];
}
static void ResetCapture() { pool=nil; video=nil; writer=nil; }
extern "C" bool BBSnapBegin(const char *path,int w,int h) {
    if(writer) return false;
    width=w; height=h;
    NSURL *url=[NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    writer=[[AVAssetWriter alloc] initWithURL:url fileType:AVFileTypeMPEG4 error:nil];
    NSDictionary *settings=@{AVVideoCodecKey:AVVideoCodecTypeH264, AVVideoWidthKey:@(w),
        AVVideoHeightKey:@(h), AVVideoCompressionPropertiesKey:@{AVVideoAverageBitRateKey:@6000000}};
    video=[AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:settings];
    video.expectsMediaDataInRealTime=YES;
    pool=[AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:video
        sourcePixelBufferAttributes:@{(id)kCVPixelBufferPixelFormatTypeKey:@(kCVPixelFormatType_32BGRA),
        (id)kCVPixelBufferWidthKey:@(w),(id)kCVPixelBufferHeightKey:@(h)}];
    if(![writer canAddInput:video]) { ResetCapture(); return false; }
    [writer addInput:video];
    if(![writer startWriting]) { ResetCapture(); return false; }
    [writer startSessionAtSourceTime:kCMTimeZero];
    outcome=0;first=0;
    return true;
}
extern "C" bool BBSnapFrame(const uint8_t *pixels) {
    if(!video.readyForMoreMediaData || !pool.pixelBufferPool)return false;
    CVPixelBufferRef frame=nullptr;
    if(CVPixelBufferPoolCreatePixelBuffer(NULL,pool.pixelBufferPool,&frame)!=kCVReturnSuccess)return false;
    CVPixelBufferLockBaseAddress(frame,0);
    for(int y=0;y<height;y++) {
        auto dst=(uint8_t*)CVPixelBufferGetBaseAddress(frame)+y*CVPixelBufferGetBytesPerRow(frame);
        auto src=pixels+(height-y-1)*width*4;
        for(int x=0;x<width;x++,dst+=4,src+=4) {
            dst[0]=src[2];dst[1]=src[1];dst[2]=src[0];dst[3]=255;
        }
    }
    CVPixelBufferUnlockBaseAddress(frame,0);
    auto now=CACurrentMediaTime();
    if(first==0)first=now;
    bool ok=[pool appendPixelBuffer:frame withPresentationTime:CMTimeMakeWithSeconds(now-first,60000)];
    CVPixelBufferRelease(frame);
    return ok;
}
extern "C" void BBSnapEnd() {
    [video markAsFinished];
    [writer finishWritingWithCompletionHandler:^{
        int status=writer.status==AVAssetWriterStatusCompleted?1:-1;
        ResetCapture();
        outcome=status;
    }];
}
extern "C" int BBSnapResult(){return outcome.load();}
extern "C" void BBSnapShare(const char *path){
    NSURL *url=[NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    dispatch_async(dispatch_get_main_queue(),^{
        UIViewController *vc=UnityGetGLViewController();
        UIActivityViewController *sheet=[[UIActivityViewController alloc] initWithActivityItems:@[url] applicationActivities:nil];
        sheet.popoverPresentationController.sourceView=vc.view;
        sheet.popoverPresentationController.sourceRect=CGRectMake(CGRectGetMidX(vc.view.bounds),CGRectGetMidY(vc.view.bounds),1,1);
        [vc presentViewController:sheet animated:YES completion:nil];
    });
}
