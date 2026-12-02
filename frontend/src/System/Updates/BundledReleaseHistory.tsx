import React, { useEffect, useState } from 'react';
import Alert from 'Components/Alert';
import Label from 'Components/Label';
import { kinds } from 'Helpers/Props';
import createAjaxRequest from 'Utilities/createAjaxRequest';
import formatDate from 'Utilities/Date/formatDate';
import translate from 'Utilities/String/translate';
import styles from './Updates.css';

interface BundledRelease {
  version: string;
  publishedOn?: string;
  installed: boolean;
  installedOn?: string;
  sections: { title: string | null; entries: string[] }[];
}

function BundledReleaseHistory({ dateFormat }: { dateFormat: string }) {
  const [releases, setReleases] = useState<BundledRelease[]>([]);
  const [error, setError] = useState(false);

  useEffect(() => {
    const { request, abortRequest } = createAjaxRequest({
      url: '/update/bundled',
      dataType: 'json',
    });
    request.done(setReleases).fail((failure: { aborted?: boolean }) => {
      if (!failure.aborted) {
        setError(true);
      }
    });
    return abortRequest;
  }, []);

  const latestKnownStable = releases.find((release) => release.publishedOn);
  if (error) {
    return (
      <Alert kind={kinds.WARNING}>
        {translate('BundledReleaseHistoryError')}
      </Alert>
    );
  }

  if (!releases.length) {
    return null;
  }

  return (
    <section aria-label={translate('BundledReleaseHistory')}>
      <h2>{translate('BundledReleaseHistory')}</h2>
      {releases.map((release) => (
        <details
          key={release.version}
          className={styles.bundledRelease}
          open={release.installed}
        >
          <summary>
            <strong className={styles.version}>{release.version}</strong>{' '}
            {release.publishedOn && (
              <time dateTime={release.publishedOn}>
                {formatDate(release.publishedOn, dateFormat)}
              </time>
            )}
            {release === latestKnownStable && (
              <Label className={styles.label}>
                {translate('LatestKnownStableRelease')}
              </Label>
            )}
            {(release.installed || release.installedOn) && (
              <Label
                className={styles.label}
                kind={release.installed ? kinds.SUCCESS : kinds.INVERSE}
              >
                {translate(
                  release.installed
                    ? 'CurrentlyInstalled'
                    : 'PreviouslyInstalled'
                )}
                {release.installedOn && (
                  <>
                    {' '}
                    <time dateTime={release.installedOn}>
                      {formatDate(release.installedOn, dateFormat)}
                    </time>
                  </>
                )}
              </Label>
            )}
          </summary>
          {release.sections.map(({ title, entries }, index) => (
            <div key={index}>
              {title && <h3>{title}</h3>}
              {title ? (
                <ul>
                  {entries.map((entry, entryIndex) => (
                    <li key={entryIndex}>{entry}</li>
                  ))}
                </ul>
              ) : (
                entries.map((entry, entryIndex) => (
                  <p key={entryIndex}>{entry}</p>
                ))
              )}
            </div>
          ))}
        </details>
      ))}
    </section>
  );
}

export default BundledReleaseHistory;
