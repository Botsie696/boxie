#import <UIKit/UIKit.h>
#import <QuartzCore/QuartzCore.h>

// Journey menu -> level launch (Assets/MobilePerf315/LaunchFreeze.cs, 2026-12-08).
// The level's picture is held over Unity's view and keeps zooming slowly into the world while the game scene loads.
// The zoom is a Core Animation animation: once committed it runs in the system's render server, so it stays smooth even
// while Unity's main thread is busy (scene activation, the load's GC, level set-up, first shader compiles). The screen is
// never black or frozen. Hide fades it out over the game's first smooth frames.
// 12-08: also the BOSS GAMES splash's hold on a fresh install (_BloopFreezeShowAt: the zoom centred on the Totem's eye).

extern "C" UIViewController* UnityGetGLViewController(void);

static UIImageView* sBloopFreeze = nil;
static UIView* sBloopDeco = nil;   // 12-08: the first launch's hearts, twinkles and loading dots over the held logo

static void BloopFreezeRemove(UIView* view)
{
    if (view == nil) return;
    [view.layer removeAllAnimations];
    for (CALayer* l in view.layer.sublayers) [l removeAllAnimations];
    [view removeFromSuperview];
}

// White shapes (tinted per particle): a heart and a four-point twinkle, drawn once.
static UIImage* BloopShape(BOOL heart, CGFloat side)
{
    UIGraphicsImageRendererFormat* fmt = [UIGraphicsImageRendererFormat preferredFormat];
    UIGraphicsImageRenderer* r = [[UIGraphicsImageRenderer alloc] initWithSize:CGSizeMake(side, side) format:fmt];
    UIImage* img = [r imageWithActions:^(UIGraphicsImageRendererContext* ctx) {
        CGFloat s = side;
        UIBezierPath* p = [UIBezierPath bezierPath];
        if (heart)
        {
            [p moveToPoint:CGPointMake(0.5 * s, 0.92 * s)];
            [p addCurveToPoint:CGPointMake(0.02 * s, 0.32 * s) controlPoint1:CGPointMake(0.18 * s, 0.70 * s) controlPoint2:CGPointMake(0.02 * s, 0.50 * s)];
            [p addCurveToPoint:CGPointMake(0.30 * s, 0.04 * s) controlPoint1:CGPointMake(0.02 * s, 0.14 * s) controlPoint2:CGPointMake(0.16 * s, 0.04 * s)];
            [p addCurveToPoint:CGPointMake(0.50 * s, 0.18 * s) controlPoint1:CGPointMake(0.40 * s, 0.04 * s) controlPoint2:CGPointMake(0.47 * s, 0.10 * s)];
            [p addCurveToPoint:CGPointMake(0.70 * s, 0.04 * s) controlPoint1:CGPointMake(0.53 * s, 0.10 * s) controlPoint2:CGPointMake(0.60 * s, 0.04 * s)];
            [p addCurveToPoint:CGPointMake(0.98 * s, 0.32 * s) controlPoint1:CGPointMake(0.84 * s, 0.04 * s) controlPoint2:CGPointMake(0.98 * s, 0.14 * s)];
            [p addCurveToPoint:CGPointMake(0.50 * s, 0.92 * s) controlPoint1:CGPointMake(0.98 * s, 0.50 * s) controlPoint2:CGPointMake(0.82 * s, 0.70 * s)];
        }
        else
        {
            [p moveToPoint:CGPointMake(0.5 * s, 0)];
            [p addQuadCurveToPoint:CGPointMake(s, 0.5 * s) controlPoint:CGPointMake(0.58 * s, 0.42 * s)];
            [p addQuadCurveToPoint:CGPointMake(0.5 * s, s) controlPoint:CGPointMake(0.58 * s, 0.58 * s)];
            [p addQuadCurveToPoint:CGPointMake(0, 0.5 * s) controlPoint:CGPointMake(0.42 * s, 0.58 * s)];
            [p addQuadCurveToPoint:CGPointMake(0.5 * s, 0) controlPoint:CGPointMake(0.42 * s, 0.42 * s)];
        }
        [p closePath];
        [[UIColor whiteColor] setFill];
        [p fill];
    }];
    return img;
}

// Candy colours of the splash (pink, lemon, sky, mint, lilac).
static UIColor* BloopCandy(int i)
{
    switch (i % 5)
    {
        case 0: return [UIColor colorWithRed:1.00 green:0.48 blue:0.71 alpha:1];
        case 1: return [UIColor colorWithRed:1.00 green:0.84 blue:0.36 alpha:1];
        case 2: return [UIColor colorWithRed:0.43 green:0.86 blue:1.00 alpha:1];
        case 3: return [UIColor colorWithRed:0.55 green:0.93 blue:0.63 alpha:1];
        default: return [UIColor colorWithRed:0.80 green:0.59 blue:1.00 alpha:1];
    }
}

// The life over the held picture: all Core Animation (emitters + repeating animations), so it keeps moving however long
// Unity's main thread is busy underneath.
static CALayer* sBloopBarFill = nil;   // the loading bar's fill (owned by the deco view's layer tree)
static CGFloat sBloopBarWidth = 0;

static UIView* BloopMakeDeco(CGRect bounds)
{
    UIView* deco = [[UIView alloc] initWithFrame:bounds];
    deco.userInteractionEnabled = NO;
    deco.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    CGFloat w = bounds.size.width, h = bounds.size.height;

    // hearts floating up from below the screen
    CAEmitterLayer* hearts = [CAEmitterLayer layer];
    hearts.frame = bounds;
    hearts.emitterShape = kCAEmitterLayerLine;
    hearts.emitterPosition = CGPointMake(w * 0.5, h + 24);
    hearts.emitterSize = CGSizeMake(w * 1.1, 1);
    hearts.beginTime = CACurrentMediaTime() - 4.0;   // already mid-flight when it appears
    UIImage* heartImg = BloopShape(YES, 64);
    NSMutableArray* cells = [NSMutableArray array];
    for (int i = 0; i < 5; i++)
    {
        CAEmitterCell* c = [CAEmitterCell emitterCell];
        c.contents = (__bridge id)heartImg.CGImage;
        c.contentsScale = heartImg.scale;
        c.color = BloopCandy(i).CGColor;
        c.birthRate = 0.45;
        c.lifetime = 9.0;
        c.velocity = h * 0.11;
        c.velocityRange = h * 0.04;
        c.emissionLongitude = -M_PI_2;
        c.emissionRange = 0.25;
        c.xAcceleration = 0;
        c.scale = 0.4;
        c.scaleRange = 0.15;
        c.spin = 0;
        c.spinRange = 0.9;
        c.alphaSpeed = -0.08;
        [cells addObject:c];
    }
    hearts.emitterCells = cells;
    [deco.layer addSublayer:hearts];

    // twinkles popping up and fading all over the picture
    CAEmitterLayer* tw = [CAEmitterLayer layer];
    tw.frame = bounds;
    tw.emitterShape = kCAEmitterLayerRectangle;
    tw.emitterMode = kCAEmitterLayerSurface;
    tw.emitterPosition = CGPointMake(w * 0.5, h * 0.47);
    tw.emitterSize = CGSizeMake(w * 0.92, h * 0.8);
    tw.beginTime = CACurrentMediaTime() - 1.5;
    UIImage* starImg = BloopShape(NO, 48);
    CAEmitterCell* star = [CAEmitterCell emitterCell];
    star.contents = (__bridge id)starImg.CGImage;
    star.contentsScale = starImg.scale;
    star.birthRate = 9;
    star.lifetime = 1.3;
    star.lifetimeRange = 0.4;
    star.velocity = 4;
    star.scale = 0.42;
    star.scaleRange = 0.2;
    star.scaleSpeed = -0.3;
    star.spin = 1.2;
    star.alphaSpeed = -0.7;
    tw.emitterCells = @[ star ];
    [deco.layer addSublayer:tw];

    // three loading dots, bouncing in turn, low in the screen
    CGFloat r = 7, gap = 26, baseY = h * 0.87;
    for (int i = 0; i < 3; i++)
    {
        CALayer* shadow = [CALayer layer];
        shadow.frame = CGRectMake(w * 0.5 + (i - 1) * gap - r, baseY + r * 0.55, 2 * r, r * 0.4);
        shadow.cornerRadius = r * 0.2;
        shadow.backgroundColor = [UIColor colorWithRed:0 green:0 blue:0.08 alpha:0.28].CGColor;
        [deco.layer addSublayer:shadow];

        CALayer* dot = [CALayer layer];
        dot.bounds = CGRectMake(0, 0, 2 * r, 2 * r);
        dot.position = CGPointMake(w * 0.5 + (i - 1) * gap, baseY);
        dot.cornerRadius = r;
        dot.backgroundColor = BloopCandy(i * 2).CGColor;
        CAKeyframeAnimation* hop = [CAKeyframeAnimation animationWithKeyPath:@"position.y"];
        hop.values = @[ @(baseY), @(baseY - 16), @(baseY), @(baseY) ];
        hop.keyTimes = @[ @0, @0.25, @0.5, @1 ];
        hop.timingFunctions = @[ [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut],
                                 [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseIn],
                                 [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionLinear] ];
        hop.duration = 0.87;
        hop.repeatCount = HUGE_VALF;
        hop.beginTime = CACurrentMediaTime() + i * 0.14;
        [dot addAnimation:hop forKey:@"hop"];
        [deco.layer addSublayer:dot];
    }

    // 12-08: a soft shine sweeping across the picture every few seconds
    CAGradientLayer* shine = [CAGradientLayer layer];
    shine.bounds = CGRectMake(0, 0, w * 0.32, h * 1.5);
    shine.position = CGPointMake(-w * 0.4, h * 0.5);
    shine.colors = @[ (__bridge id)[UIColor colorWithWhite:1 alpha:0].CGColor,
                      (__bridge id)[UIColor colorWithWhite:1 alpha:0.20].CGColor,
                      (__bridge id)[UIColor colorWithWhite:1 alpha:0].CGColor ];
    shine.startPoint = CGPointMake(0, 0.5);
    shine.endPoint = CGPointMake(1, 0.5);
    shine.transform = CATransform3DMakeRotation((CGFloat)(18.0 * M_PI / 180.0), 0, 0, 1);
    CABasicAnimation* sweep = [CABasicAnimation animationWithKeyPath:@"position.x"];
    sweep.fromValue = @(-w * 0.4);
    sweep.toValue = @(w * 1.4);
    sweep.duration = 1.5;
    sweep.timingFunction = [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseInEaseOut];
    CAAnimationGroup* sweepEvery = [CAAnimationGroup animation];
    sweepEvery.animations = @[ sweep ];
    sweepEvery.duration = 3.4;
    sweepEvery.repeatCount = HUGE_VALF;
    sweepEvery.beginTime = CACurrentMediaTime() + 0.6;
    [shine addAnimation:sweepEvery forKey:@"sweep"];
    [deco.layer insertSublayer:shine atIndex:0];

    // 12-08: a candy loading bar that keeps filling (eases towards the end, never sits still), above the dots
    CGFloat barW = MIN(w * 0.56, 300), barH = 12, barY = h * 0.815;
    CALayer* track = [CALayer layer];
    track.frame = CGRectMake((w - barW) * 0.5, barY - barH * 0.5, barW, barH);
    track.cornerRadius = barH * 0.5;
    track.masksToBounds = YES;
    track.backgroundColor = [UIColor colorWithRed:0.05 green:0.06 blue:0.2 alpha:0.35].CGColor;
    track.borderColor = [UIColor colorWithWhite:1 alpha:0.55].CGColor;
    track.borderWidth = 1.5;
    CAGradientLayer* fill = [CAGradientLayer layer];
    fill.anchorPoint = CGPointMake(0, 0.5);
    fill.bounds = CGRectMake(0, 0, barW * 0.96, barH);
    fill.position = CGPointMake(0, barH * 0.5);
    fill.cornerRadius = barH * 0.5;
    fill.colors = @[ (__bridge id)BloopCandy(0).CGColor, (__bridge id)BloopCandy(2).CGColor, (__bridge id)BloopCandy(4).CGColor ];
    fill.startPoint = CGPointMake(0, 0.5);
    fill.endPoint = CGPointMake(1, 0.5);
    CAKeyframeAnimation* grow = [CAKeyframeAnimation animationWithKeyPath:@"bounds.size.width"];
    grow.values = @[ @(barH), @(barW * 0.38), @(barW * 0.64), @(barW * 0.80), @(barW * 0.90), @(barW * 0.96) ];
    grow.keyTimes = @[ @0, @0.08, @0.22, @0.42, @0.66, @1 ];
    grow.duration = 24;
    grow.calculationMode = kCAAnimationCubic;
    grow.fillMode = kCAFillModeForwards;
    grow.removedOnCompletion = NO;
    [fill addAnimation:grow forKey:@"fill"];
    [track addSublayer:fill];
    CAGradientLayer* glint = [CAGradientLayer layer];
    glint.bounds = CGRectMake(0, 0, 46, barH);
    glint.position = CGPointMake(-30, barH * 0.5);
    glint.colors = @[ (__bridge id)[UIColor colorWithWhite:1 alpha:0].CGColor,
                      (__bridge id)[UIColor colorWithWhite:1 alpha:0.7].CGColor,
                      (__bridge id)[UIColor colorWithWhite:1 alpha:0].CGColor ];
    glint.startPoint = CGPointMake(0, 0.5);
    glint.endPoint = CGPointMake(1, 0.5);
    CABasicAnimation* run = [CABasicAnimation animationWithKeyPath:@"position.x"];
    run.fromValue = @(-30);
    run.toValue = @(barW + 30);
    run.duration = 0.9;
    CAAnimationGroup* runEvery = [CAAnimationGroup animation];
    runEvery.animations = @[ run ];
    runEvery.duration = 1.6;
    runEvery.repeatCount = HUGE_VALF;
    [glint addAnimation:runEvery forKey:@"run"];
    [track addSublayer:glint];
    [deco.layer addSublayer:track];
    sBloopBarFill = fill;
    sBloopBarWidth = barW;

    deco.alpha = 0;   // faded in once it is on screen (_BloopFreezeDecorate)
    return deco;
}

extern "C" {
    // 12-08: style 1 = the splash's hearts, twinkles and loading dots over the picture now up (until _BloopFreezeHide).
    void _BloopFreezeDecorate(int style)
    {
        if (style == 0 || sBloopFreeze == nil || sBloopFreeze.superview == nil) return;
        if (sBloopDeco != nil) { sBloopBarFill = nil; BloopFreezeRemove(sBloopDeco); sBloopDeco = nil; }
        UIView* host = sBloopFreeze.superview;
        UIView* deco = BloopMakeDeco(host.bounds);
        [host insertSubview:deco aboveSubview:sBloopFreeze];
        sBloopDeco = deco;
        [UIView animateWithDuration:0.35 animations:^{ deco.alpha = 1; }];
        // 12-08: the picture breathes gently on top of its zoom (additive), so it never rests still
        CABasicAnimation* breathe = [CABasicAnimation animationWithKeyPath:@"transform.scale"];
        breathe.additive = YES;
        breathe.fromValue = @0.0;
        breathe.toValue = @0.022;
        breathe.duration = 1.15;
        breathe.autoreverses = YES;
        breathe.repeatCount = HUGE_VALF;
        breathe.timingFunction = [CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseInEaseOut];
        [sBloopFreeze.layer addAnimation:breathe forKey:@"bloopBreathe"];
        [CATransaction flush];
    }

    int _BloopFreezeShowAt(const unsigned char* rgba, int w, int h, float zoomTo, float seconds, float anchorX, float anchorY);

    // rgba: w x h RGBA32 pixels, rows bottom-up (Unity's texture layout). Returns 1 when the picture is up.
    int _BloopFreezeShow(const unsigned char* rgba, int w, int h, float zoomTo, float seconds)
    {
        return _BloopFreezeShowAt(rgba, w, h, zoomTo, seconds, 0.5f, 0.5f);
    }

    // The same, zooming about (anchorX, anchorY): 0..1 of the view, (0, 0) = top-left (UIKit).
    int _BloopFreezeShowAt(const unsigned char* rgba, int w, int h, float zoomTo, float seconds, float anchorX, float anchorY)
    {
        if (rgba == NULL || w <= 0 || h <= 0) return 0;
        UIViewController* vc = UnityGetGLViewController();
        UIView* host = vc != nil ? vc.view : nil;
        if (host == nil) return 0;
        if (sBloopFreeze != nil) { BloopFreezeRemove(sBloopFreeze); sBloopFreeze = nil; }
        if (sBloopDeco != nil) { sBloopBarFill = nil; BloopFreezeRemove(sBloopDeco); sBloopDeco = nil; }

        size_t stride = (size_t)w * 4;
        NSMutableData* data = [NSMutableData dataWithLength:stride * (size_t)h];
        if (data == nil) return 0;
        unsigned char* dst = (unsigned char*)data.mutableBytes;
        for (int y = 0; y < h; y++)   // Core Graphics wants the top row first
            memcpy(dst + (size_t)y * stride, rgba + (size_t)(h - 1 - y) * stride, stride);

        CGDataProviderRef provider = CGDataProviderCreateWithCFData((__bridge CFDataRef)data);
        if (provider == NULL) return 0;
        CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        CGImageRef cg = CGImageCreate((size_t)w, (size_t)h, 8, 32, stride, space,
                                      (CGBitmapInfo)(kCGBitmapByteOrderDefault | kCGImageAlphaNoneSkipLast),
                                      provider, NULL, false, kCGRenderingIntentDefault);
        if (space != NULL) CGColorSpaceRelease(space);
        CGDataProviderRelease(provider);
        if (cg == NULL) return 0;
        UIImage* image = [UIImage imageWithCGImage:cg];
        CGImageRelease(cg);
        if (image == nil) return 0;

        UIImageView* view = [[UIImageView alloc] initWithFrame:host.bounds];
        view.image = image;
        view.contentMode = UIViewContentModeScaleToFill;
        view.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
        view.userInteractionEnabled = YES;   // taps wait for the game, as under Unity's own curtain
        CGFloat ax = anchorX < 0.0f ? 0.0f : (anchorX > 1.0f ? 1.0f : anchorX);
        CGFloat ay = anchorY < 0.0f ? 0.0f : (anchorY > 1.0f ? 1.0f : anchorY);
        view.layer.anchorPoint = CGPointMake(ax, ay);   // the zoom's centre; the frame stays the host's bounds
        view.frame = host.bounds;

        CGFloat to = zoomTo > 1.0f ? zoomTo : 1.0f;
        CATransform3D end = CATransform3DMakeScale(to, to, 1.0);
        view.layer.transform = end;   // where the zoom rests if the load outlasts it
        CABasicAnimation* zoom = [CABasicAnimation animationWithKeyPath:@"transform"];
        zoom.fromValue = [NSValue valueWithCATransform3D:CATransform3DIdentity];
        zoom.toValue = [NSValue valueWithCATransform3D:end];
        zoom.duration = seconds > 0.1f ? seconds : 0.1f;
        zoom.timingFunction = [CAMediaTimingFunction functionWithControlPoints:0.22f :0.6f :0.35f :1.0f];   // eases out, never stops dead
        [view.layer addAnimation:zoom forKey:@"bloopZoom"];

        [host addSubview:view];
        sBloopFreeze = view;
        [CATransaction flush];   // on screen before the next (long) Unity frame starts
        return 1;
    }

    void _BloopFreezeHide(float seconds)
    {
        UIImageView* view = sBloopFreeze;
        UIView* deco = sBloopDeco;
        CALayer* fill = sBloopBarFill;
        sBloopFreeze = nil;
        sBloopDeco = nil;
        sBloopBarFill = nil;
        if (view == nil && deco == nil) return;
        if (fill != nil && seconds > 0.01f)   // ready: the bar runs to the end as the picture fades
        {
            CALayer* now = fill.presentationLayer;
            CGFloat from = now != nil ? now.bounds.size.width : fill.bounds.size.width;
            [fill removeAnimationForKey:@"fill"];
            [CATransaction begin];
            [CATransaction setDisableActions:YES];
            fill.bounds = CGRectMake(0, 0, sBloopBarWidth, fill.bounds.size.height);
            [CATransaction commit];
            CABasicAnimation* full = [CABasicAnimation animationWithKeyPath:@"bounds.size.width"];
            full.fromValue = @(from);
            full.toValue = @(sBloopBarWidth);
            full.duration = seconds < 0.2f ? seconds : 0.2f;
            [fill addAnimation:full forKey:@"full"];
        }
        if (seconds <= 0.01f) { BloopFreezeRemove(view); BloopFreezeRemove(deco); return; }
        if (view != nil) view.userInteractionEnabled = NO;
        [UIView animateWithDuration:seconds
                              delay:0
                            options:UIViewAnimationOptionCurveEaseInOut
                         animations:^{ if (view != nil) view.alpha = 0.0f; if (deco != nil) deco.alpha = 0.0f; }
                         completion:^(BOOL finished) { BloopFreezeRemove(view); BloopFreezeRemove(deco); }];
    }
}
