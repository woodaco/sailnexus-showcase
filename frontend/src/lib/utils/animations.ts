import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { TextPlugin } from 'gsap/TextPlugin';

gsap.registerPlugin(ScrollTrigger, TextPlugin);

// Animation presets for consistent motion design
export const ANIMATION_PRESETS = {
  // Easing curves
  easing: {
    smooth: 'power2.out',
    bouncy: 'back.out(1.7)',
    elastic: 'elastic.out(1, 0.5)',
    sharp: 'power3.inOut',
    gentle: 'power1.inOut'
  },
  
  // Duration presets
  duration: {
    instant: 0.1,
    fast: 0.3,
    normal: 0.5,
    slow: 0.8,
    glacial: 1.2
  },
  
  // Common transform values
  transforms: {
    slideUp: { y: 30, opacity: 0 },
    slideDown: { y: -30, opacity: 0 },
    slideLeft: { x: 30, opacity: 0 },
    slideRight: { x: -30, opacity: 0 },
    scaleIn: { scale: 0.8, opacity: 0 },
    scaleOut: { scale: 1.1, opacity: 0 },
    fadeIn: { opacity: 0 },
    rotateIn: { rotation: 10, opacity: 0 }
  }
};

// Timeline creation helpers
export class AnimationTimeline {
  private tl: gsap.core.Timeline;
  
  constructor(options?: gsap.TimelineVars) {
    this.tl = gsap.timeline(options);
  }
  
  // Staggered entrance animations
  staggerIn(elements: string | Element[], options: {
    animation?: keyof typeof ANIMATION_PRESETS.transforms;
    duration?: keyof typeof ANIMATION_PRESETS.duration;
    easing?: keyof typeof ANIMATION_PRESETS.easing;
    stagger?: number;
    delay?: number;
  } = {}) {
    const {
      animation = 'slideUp',
      duration = 'normal',
      easing = 'smooth',
      stagger = 0.1,
      delay = 0
    } = options;
    
    this.tl.fromTo(elements, 
      ANIMATION_PRESETS.transforms[animation],
      {
        opacity: 1,
        x: 0,
        y: 0,
        scale: 1,
        rotation: 0,
        duration: ANIMATION_PRESETS.duration[duration],
        ease: ANIMATION_PRESETS.easing[easing],
        stagger,
        delay
      }
    );
    
    return this;
  }
  
  // Sequential animations
  addAnimation(target: string | Element, from: gsap.TweenVars, to: gsap.TweenVars, position?: string | number) {
    this.tl.fromTo(target, from, to, position);
    return this;
  }
  
  addLabel(label: string, position?: string | number) {
    this.tl.addLabel(label, position);
    return this;
  }
  
  // Play the timeline
  play() {
    return this.tl.play();
  }
  
  // Get the timeline for further manipulation
  getTimeline() {
    return this.tl;
  }
}

// Pre-built animation functions
export const animations = {
  // Page entrance animation
  pageEnter: (container: string | Element) => {
    const tl = new AnimationTimeline();
    
    gsap.set(container, { opacity: 0 });
    
    // Animate in
    tl.addAnimation(container, 
      { opacity: 0, y: 20 },
      { 
        opacity: 1, 
        y: 0, 
        duration: ANIMATION_PRESETS.duration.normal,
        ease: ANIMATION_PRESETS.easing.smooth
      }
    );
    
    return tl;
  },
  
  // Card hover effects
  cardHover: {
    enter: (element: Element) => {
      gsap.to(element, {
        y: -8,
        scale: 1.02,
        boxShadow: '0 20px 40px rgba(0,0,0,0.15)',
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth
      });
    },
    
    leave: (element: Element) => {
      gsap.to(element, {
        y: 0,
        scale: 1,
        boxShadow: '0 4px 6px rgba(0,0,0,0.1)',
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth
      });
    }
  },
  
  // Button press animation
  buttonPress: (element: Element) => {
    gsap.to(element, {
      scale: 0.95,
      duration: 0.1,
      ease: 'power2.out',
      yoyo: true,
      repeat: 1
    });
  },
  
  // Loading spinner with bounce
  loadingBounce: (elements: string | Element[]) => {
    gsap.to(elements, {
      y: -10,
      duration: 0.6,
      ease: 'power2.out',
      stagger: 0.1,
      repeat: -1,
      yoyo: true
    });
  },
  
  // Notification slide in
  notificationSlideIn: (element: Element, direction: 'left' | 'right' | 'top' | 'bottom' = 'right') => {
    const transforms = {
      left: { x: -100 },
      right: { x: 100 },
      top: { y: -100 },
      bottom: { y: 100 }
    };
    
    gsap.fromTo(element,
      { ...transforms[direction], opacity: 0 },
      {
        x: 0,
        y: 0,
        opacity: 1,
        duration: ANIMATION_PRESETS.duration.normal,
        ease: ANIMATION_PRESETS.easing.bouncy
      }
    );
  },
  
  // Count up animation
  countUp: (element: Element, start: number, end: number, duration: number = 2) => {
    const obj = { value: start };
    gsap.to(obj, {
      value: end,
      duration,
      ease: 'power2.out',
      onUpdate: () => {
        if (element.textContent !== null) {
          element.textContent = Math.round(obj.value).toLocaleString();
        }
      }
    });
  },
  
  // Reveal text animation
  textReveal: (element: Element, text: string) => {
    gsap.to(element, {
      duration: text.length * 0.05,
      text: text,
      ease: 'none'
    });
  },
  
  // Floating animation for elements
  float: (element: Element, intensity: number = 10) => {
    gsap.to(element, {
      y: intensity,
      duration: 2,
      ease: 'power1.inOut',
      repeat: -1,
      yoyo: true
    });
  },
  
  // Pulse animation
  pulse: (element: Element, scale: number = 1.05) => {
    gsap.to(element, {
      scale,
      duration: 1,
      ease: 'power2.inOut',
      repeat: -1,
      yoyo: true
    });
  },
  
  // Scroll-triggered animations
  scrollReveal: (elements: string | Element | Element[], options: {
    trigger?: string | Element;
    start?: string;
    end?: string;
    animation?: keyof typeof ANIMATION_PRESETS.transforms;
    stagger?: number;
  } = {}) => {
    const {
      trigger = elements,
      start = 'top 80%',
      end = 'bottom 20%',
      animation = 'slideUp',
      stagger = 0.1
    } = options;
    
    gsap.fromTo(elements,
      ANIMATION_PRESETS.transforms[animation],
      {
        opacity: 1,
        x: 0,
        y: 0,
        scale: 1,
        rotation: 0,
        duration: ANIMATION_PRESETS.duration.normal,
        ease: ANIMATION_PRESETS.easing.smooth,
        stagger,
        scrollTrigger: {
          trigger,
          start,
          end,
          toggleActions: 'play none none reverse'
        }
      }
    );
  },
  
  // Modal animations
  modal: {
    open: (backdrop: Element, content: Element) => {
      const tl = gsap.timeline();
      
      tl.fromTo(backdrop,
        { opacity: 0 },
        { 
          opacity: 1, 
          duration: ANIMATION_PRESETS.duration.fast,
          ease: ANIMATION_PRESETS.easing.smooth 
        }
      )
      .fromTo(content,
        { scale: 0.8, opacity: 0, y: 30 },
        {
          scale: 1,
          opacity: 1,
          y: 0,
          duration: ANIMATION_PRESETS.duration.normal,
          ease: ANIMATION_PRESETS.easing.bouncy
        },
        '-=0.2'
      );
      
      return tl;
    },
    
    close: (backdrop: Element, content: Element) => {
      const tl = gsap.timeline();
      
      tl.to(content, {
        scale: 0.8,
        opacity: 0,
        y: -30,
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth
      })
      .to(backdrop, {
        opacity: 0,
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth
      }, '-=0.1');
      
      return tl;
    }
  },
  
  // Navigation transitions
  navigation: {
    mobileMenuOpen: (menu: Element, items: Element[]) => {
      const tl = gsap.timeline();
      
      tl.fromTo(menu,
        { opacity: 0, y: -20 },
        {
          opacity: 1,
          y: 0,
          duration: ANIMATION_PRESETS.duration.fast,
          ease: ANIMATION_PRESETS.easing.smooth
        }
      )
      .fromTo(items,
        { opacity: 0, x: -20 },
        {
          opacity: 1,
          x: 0,
          duration: ANIMATION_PRESETS.duration.normal,
          ease: ANIMATION_PRESETS.easing.smooth,
          stagger: 0.05
        },
        '-=0.2'
      );
      
      return tl;
    },
    
    mobileMenuClose: (menu: Element, items: Element[]) => {
      const tl = gsap.timeline();
      
      tl.to(items, {
        opacity: 0,
        x: -20,
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth,
        stagger: 0.02
      })
      .to(menu, {
        opacity: 0,
        y: -20,
        duration: ANIMATION_PRESETS.duration.fast,
        ease: ANIMATION_PRESETS.easing.smooth
      }, '-=0.1');
      
      return tl;
    }
  }
};

// Utility functions
export const animationUtils = {
  // Kill all animations on an element
  killAnimations: (target: string | Element) => {
    gsap.killTweensOf(target);
  },
  
  setInitialState: (elements: string | Element[], state: gsap.TweenVars) => {
    gsap.set(elements, state);
  },
  
  // Batch animate multiple elements
  batchAnimate: (elements: Element[], animation: (element: Element, index: number) => void) => {
    elements.forEach((element, index) => {
      animation(element, index);
    });
  },
  
  // Create a master timeline for complex sequences
  createMasterTimeline: (options?: gsap.TimelineVars) => {
    return new AnimationTimeline(options);
  },
  
  // Responsive animation based on device
  responsiveAnimation: (
    desktop: () => void,
    tablet: () => void,
    mobile: () => void
  ) => {
    const width = window.innerWidth;
    
    if (width >= 1024) {
      desktop();
    } else if (width >= 768) {
      tablet();
    } else {
      mobile();
    }
  }
};

// Performance optimization
export const performance = {
  // Enable GPU acceleration for better performance
  enableGPU: (elements: string | Element[]) => {
    gsap.set(elements, { 
      transformStyle: 'preserve-3d',
      backfaceVisibility: 'hidden',
      perspective: 1000 
    });
  },
  
  // Optimize for mobile devices
  optimizeForMobile: () => {
    // Reduce animation complexity on mobile
    const isMobile = window.innerWidth < 768;
    
    if (isMobile) {
      gsap.globalTimeline.timeScale(1.5); // Speed up animations
      gsap.config({ 
        force3D: true,
        nullTargetWarn: false 
      });
    }
  }
};

export default animations;