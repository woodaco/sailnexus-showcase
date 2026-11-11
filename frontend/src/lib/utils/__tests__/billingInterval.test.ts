import { describe, it, expect } from 'vitest';
import {
  annualSavingsPercent,
  billingParamToInterval,
  intervalShort,
  planPriceFor
} from '../billingInterval';

describe('billingInterval (S05, FIND-082)', () => {
  it('maps the ?billing= param to the checkout interval', () => {
    expect(billingParamToInterval('annual')).toBe('year');
    expect(billingParamToInterval('YEARLY')).toBe('year');
    expect(billingParamToInterval('year')).toBe('year');
    expect(billingParamToInterval('monthly')).toBe('month');
    expect(billingParamToInterval(null)).toBe('month');
    expect(billingParamToInterval('weekly')).toBe('month');
  });

  it('quotes the catalog price for the interval, never a derived one', () => {
    expect(planPriceFor({ price: 29, annualPrice: 290 }, 'year')).toBe(290);
    expect(planPriceFor({ price: 29, annualPrice: 290 }, 'month')).toBe(29);
    expect(planPriceFor({ price: 9, annualPrice: null }, 'year')).toBeNull();
    expect(planPriceFor({ price: 9 }, 'year')).toBeNull();
  });

  it('computes the annual saving from the real amounts', () => {
    expect(annualSavingsPercent({ price: 29, annualPrice: 290 })).toBe(17);
    expect(annualSavingsPercent({ price: 10, annualPrice: 96 })).toBe(20);
    expect(annualSavingsPercent({ price: 10, annualPrice: 120 })).toBeNull();
    expect(annualSavingsPercent({ price: 0, annualPrice: 0 })).toBeNull();
    expect(annualSavingsPercent({ price: 9 })).toBeNull();
  });

  it('abbreviates the interval', () => {
    expect(intervalShort('year')).toBe('yr');
    expect(intervalShort('month')).toBe('mo');
    expect(intervalShort(undefined)).toBe('mo');
  });
});
