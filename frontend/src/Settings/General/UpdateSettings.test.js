/** @jest-environment-options {"html":"<!doctype html><html><body><div id='portal-root'></div></body></html>"} */
import { fireEvent, render, screen } from '@testing-library/react';
import React from 'react';
import { MemoryRouter } from 'react-router-dom';
import UpdateSettings from './UpdateSettings';

jest.mock('Utilities/String/translate', () => (key, tokens) => tokens?.branch ?? key);

function renderSettings(branch, packageUpdateMechanism = 'builtIn') {
  const change = jest.fn();
  render(
    <UpdateSettings
      advancedSettings={true}
      isWindows={false}
      packageUpdateMechanism={packageUpdateMechanism}
      settings={{
        branch: { value: branch },
        updateAutomatically: { value: false },
        updateMechanism: { value: packageUpdateMechanism },
        updateScriptPath: { value: '' }
      }}
      onInputChange={change}
    />,
    { wrapper: MemoryRouter }
  );
  return change;
}

test('shows all three channels when Develop is selected and changes to Staging', () => {
  const change = renderSettings('develop');
  const select = screen.getByRole('button', { name: 'UpdateChannel UpdateChannelDevelopment' });
  fireEvent.click(select);
  expect(screen.getByText('UpdateChannelStable')).toBeInTheDocument();
  expect(screen.getAllByText('UpdateChannelDevelopment')).toHaveLength(2);
  fireEvent.click(screen.getByText('UpdateChannelStaging'));
  expect(change).toHaveBeenCalledWith({ name: 'branch', value: 'staging' });
});

test('shows the legacy master alias as Stable and keeps a package-managed selection disabled', () => {
  const change = renderSettings('master', 'docker');
  expect(screen.getByRole('button', { name: 'UpdateChannel UpdateChannelStable' })).toBeDisabled();
  expect(change).not.toHaveBeenCalled();
});

test('keeps a saved custom branch when the settings page opens', () => {
  const change = renderSettings('nightly');
  expect(screen.getByRole('button', { name: 'UpdateChannel nightly' })).toBeVisible();
  expect(change).not.toHaveBeenCalled();
});
