import { act, fireEvent, render, screen } from '@testing-library/react';
import $ from 'jquery';
import React from 'react';
import createAjaxRequest from 'Utilities/createAjaxRequest';
import BundledReleaseHistory from './BundledReleaseHistory';

jest.mock('Utilities/createAjaxRequest');
jest.mock('Utilities/String/translate', () => (key) => key);

test('shows bundled release notes and local install history with one local request', () => {
  const request = $.Deferred();
  createAjaxRequest.mockReturnValueOnce({ request, abortRequest: jest.fn() });
  render(<BundledReleaseHistory dateFormat="yyyy-MM-dd" />);

  expect(createAjaxRequest).toHaveBeenCalledTimes(1);
  expect(createAjaxRequest).toHaveBeenCalledWith({ url: '/update/bundled', dataType: 'json' });

  act(() => request.resolve([
    {
      version: '2.0.1',
      publishedOn: '2026-12-02',
      installed: true,
      sections: [
        { title: 'Added', entries: ['Added a library tool.'] },
        { title: 'Fixed', entries: ['Fixed torrent connections.'] }
      ]
    },
    {
      version: '2.0.0',
      publishedOn: '2026-11-30',
      installedOn: '2026-11-28T12:00:00Z',
      sections: [{ title: 'Fixed', entries: ['Improved the first launch.'] }]
    }
  ]));

  const active = screen.getByText('2.0.1').closest('details');
  expect(active).toHaveAttribute('open');
  expect(active).toHaveTextContent('LatestKnownStableRelease');
  expect(active).toHaveTextContent('CurrentlyInstalled');
  expect(active).toHaveTextContent('2026-12-02');
  expect(screen.getByText('Added a library tool.')).toBeVisible();
  expect(screen.getByText('Fixed torrent connections.')).toBeVisible();
  const previous = screen.getByText('2.0.0').closest('summary');
  expect(previous).toHaveTextContent('PreviouslyInstalled');
  expect(previous.querySelector('time[datetime="2026-11-28T12:00:00Z"]')).toBeVisible();
  fireEvent.click(previous);
  expect(previous.parentElement).toHaveAttribute('open');
  expect(screen.getByText('Improved the first launch.')).toBeVisible();
});
