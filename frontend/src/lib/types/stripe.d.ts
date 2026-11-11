/**
 * Type declarations for @stripe/stripe-js module.
 * This provides ambient type definitions so we can dynamically import
 * the Stripe library without a compile-time dependency.
 */
declare module '@stripe/stripe-js' {
  export interface Stripe {
    elements(options?: StripeElementsOptions): StripeElements;
    confirmCardSetup(
      clientSecret: string,
      data?: ConfirmCardSetupData
    ): Promise<{ setupIntent?: SetupIntent; error?: StripeError }>;
    confirmPayment(options: ConfirmPaymentOptions): Promise<{ error?: StripeError }>;
  }

  export interface StripeElementsOptions {
    appearance?: {
      theme?: string;
      variables?: Record<string, string>;
    };
  }

  export interface StripeElements {
    create(
      elementType: 'card',
      options?: StripeCardElementOptions
    ): StripeCardElement;
  }

  export interface StripeCardElementOptions {
    style?: {
      base?: Record<string, unknown>;
      invalid?: Record<string, unknown>;
    };
  }

  export interface StripeCardElement {
    mount(domElement: string | HTMLElement): void;
    destroy(): void;
    on(event: 'change', handler: (event: StripeCardElementChangeEvent) => void): void;
    on(event: string, handler: (event: unknown) => void): void;
  }

  export interface StripeCardElementChangeEvent {
    complete: boolean;
    error?: StripeError;
  }

  export interface ConfirmCardSetupData {
    payment_method: {
      card: StripeCardElement;
    };
  }

  export interface ConfirmPaymentOptions {
    clientSecret: string;
    confirmParams: {
      return_url: string;
    };
  }

  export interface SetupIntent {
    payment_method: string | null;
  }

  export interface StripeError {
    message?: string;
    type?: string;
    code?: string;
  }

  export function loadStripe(publishableKey: string): Promise<Stripe | null>;
}
