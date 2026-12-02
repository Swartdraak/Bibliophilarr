/** @jest-environment-options {"html":"<!doctype html><html><body><div id='portal-root'></div></body></html>"} */
import { fireEvent, render, screen } from '@testing-library/react';
import React from 'react';
import SecuritySettings from './SecuritySettings';

jest.mock('Components/Modal/ConfirmModal', () => () => null);
jest.mock('Utilities/String/translate', () => (key) => key);

test('credential controls request a new password and still accept an intentional edit', () => {
  const onInputChange = jest.fn();
  render(
    <SecuritySettings
      settings={{
        authenticationMethod: { value: 'forms' },
        authenticationRequired: { value: 'enabled' },
        username: { value: 'fixture-user' },
        password: { value: '' },
        passwordConfirmation: { value: '' },
        apiKey: { value: 'fixture-key' },
        certificateValidation: { value: 'enabled' }
      }}
      isResettingApiKey={false}
      onInputChange={onInputChange}
      onConfirmResetApiKey={jest.fn()}
    />
  );

  const password = screen.getByLabelText('Password');
  const confirmation = screen.getByLabelText('PasswordConfirmation');
  expect(password).toHaveAttribute('autocomplete', 'new-password');
  expect(confirmation).toHaveAttribute('autocomplete', 'new-password');
  expect(onInputChange).not.toHaveBeenCalled();
  fireEvent.change(password, { target: { value: 'replacement-fixture' } });
  expect(onInputChange).toHaveBeenCalledWith({ name: 'password', value: 'replacement-fixture' });
});
