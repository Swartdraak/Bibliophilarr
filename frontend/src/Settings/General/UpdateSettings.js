import PropTypes from 'prop-types';
import React from 'react';
import FieldSet from 'Components/FieldSet';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { inputTypes, sizes } from 'Helpers/Props';
import titleCase from 'Utilities/String/titleCase';
import translate from 'Utilities/String/translate';

const branchLabels = {
  main: 'UpdateChannelStable',
  staging: 'UpdateChannelStaging',
  develop: 'UpdateChannelDevelopment'
};

function UpdateSettings(props) {
  const {
    advancedSettings,
    settings,
    packageUpdateMechanism,
    onInputChange
  } = props;

  const {
    branch,
    updateAutomatically,
    updateMechanism,
    updateScriptPath
  } = settings;

  if (!advancedSettings) {
    return null;
  }

  const usingExternalUpdateMechanism = packageUpdateMechanism !== 'builtIn';
  const displayedBranch = branch.value === 'master' ? 'main' : branch.value;
  const branchOptions = Object.entries(branchLabels)
    .map(([key, label]) => ({ key, value: translate(label) }));
  if (displayedBranch && !branchOptions.some((option) => option.key === displayedBranch)) {
    branchOptions.push({
      key: displayedBranch,
      value: translate('UpdateChannelLegacy', { branch: displayedBranch }),
      isDisabled: true
    });
  }

  const updateOptions = [];

  if (usingExternalUpdateMechanism) {
    updateOptions.push({
      key: packageUpdateMechanism,
      value: titleCase(packageUpdateMechanism)
    });
  } else {
    updateOptions.push({ key: 'builtIn', value: translate('BuiltIn') });
  }

  updateOptions.push({ key: 'script', value: translate('Script') });

  return (
    <FieldSet legend={translate('Updates')}>
      <FormGroup
        advancedSettings={advancedSettings}
        isAdvanced={true}
      >
        <FormLabel id="update-channel-label">{translate('UpdateChannel')}</FormLabel>

        <FormInputGroup
          type={inputTypes.SELECT}
          name="branch"
          inputId="update-channel"
          labelId="update-channel-label"
          helpText={usingExternalUpdateMechanism ? translate('BranchUpdateMechanism') : translate('UpdateChannelHelpText')}
          helpLink="/system/wiki/system"
          {...branch}
          value={displayedBranch}
          values={branchOptions}
          onChange={onInputChange}
          isDisabled={usingExternalUpdateMechanism}
        />
      </FormGroup>

      <div>
        <FormGroup
          advancedSettings={advancedSettings}
          isAdvanced={true}
          size={sizes.MEDIUM}
        >
          <FormLabel>{translate('Automatic')}</FormLabel>

          <FormInputGroup
            type={inputTypes.CHECK}
            name="updateAutomatically"
            helpText={translate('UpdateAutomaticallyHelpText')}
            helpTextWarning={updateMechanism.value === 'docker' ? translate('AutomaticUpdatesDisabledDocker') : undefined}
            onChange={onInputChange}
            {...updateAutomatically}
          />
        </FormGroup>

        <FormGroup
          advancedSettings={advancedSettings}
          isAdvanced={true}
        >
          <FormLabel>{translate('Mechanism')}</FormLabel>

          <FormInputGroup
            type={inputTypes.SELECT}
            name="updateMechanism"
            values={updateOptions}
            helpText={translate('UpdateMechanismHelpText')}
            helpLink="/system/wiki/system"
            onChange={onInputChange}
            {...updateMechanism}
          />
        </FormGroup>

        {
          updateMechanism.value === 'script' &&
            <FormGroup
              advancedSettings={advancedSettings}
              isAdvanced={true}
            >
              <FormLabel>{translate('ScriptPath')}</FormLabel>

              <FormInputGroup
                type={inputTypes.TEXT}
                name="updateScriptPath"
                helpText={translate('UpdateScriptPathHelpText')}
                onChange={onInputChange}
                {...updateScriptPath}
              />
            </FormGroup>
        }
      </div>
    </FieldSet>
  );
}

UpdateSettings.propTypes = {
  advancedSettings: PropTypes.bool.isRequired,
  settings: PropTypes.object.isRequired,
  isWindows: PropTypes.bool.isRequired,
  packageUpdateMechanism: PropTypes.string.isRequired,
  onInputChange: PropTypes.func.isRequired
};

export default UpdateSettings;
