import { describe, it, expect, vi } from 'vitest';
import { render, fireEvent } from '@testing-library/svelte';
import BoatLookupSearchBox from '$lib/components/market-map/BoatLookupSearchBox.svelte';

describe('BoatLookupSearchBox', () => {
  it('parses a numeric boat id and fires onLookup', async () => {
    const onLookup = vi.fn();
    const { getByLabelText, getByRole } = render(BoatLookupSearchBox, { props: { onLookup } });
    await fireEvent.input(getByLabelText(/Boat URL or ID/i), { target: { value: '4242' } });
    await fireEvent.click(getByRole('button', { name: /show in map/i }));
    expect(onLookup).toHaveBeenCalledWith(4242);
  });

  it('extracts the id from a /app/boats/<id> URL', async () => {
    const onLookup = vi.fn();
    const { getByLabelText, getByRole } = render(BoatLookupSearchBox, { props: { onLookup } });
    await fireEvent.input(getByLabelText(/Boat URL or ID/i), {
      target: { value: 'https://sailnexus.test/app/boats/2025/some-slug' },
    });
    await fireEvent.click(getByRole('button', { name: /show in map/i }));
    expect(onLookup).toHaveBeenCalledWith(2025);
  });

  it('surfaces an error and does NOT fire onLookup on unparseable input', async () => {
    const onLookup = vi.fn();
    const { getByLabelText, getByRole, container } = render(BoatLookupSearchBox, { props: { onLookup } });
    await fireEvent.input(getByLabelText(/Boat URL or ID/i), {
      target: { value: 'not a url or id' },
    });
    await fireEvent.click(getByRole('button', { name: /show in map/i }));
    expect(onLookup).not.toHaveBeenCalled();
    expect(container.textContent).toContain("Couldn't read a boat id");
  });
});
