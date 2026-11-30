import { useEffect, useRef } from 'react';
import type { ReactNode } from 'react';
import { useBlocker } from 'react-router';

import './FormPage.css';

export interface FormTab {
  id: string;
  label: string;
  /** Брой грешки в таба — показва се като точка до името. */
  errors?: number;
  content: ReactNode;
}

interface FormPageProps {
  title: string;
  description?: string;
  tabs: FormTab[];
  activeTab: string;
  onTabChange: (id: string) => void;

  dirty: boolean;
  saving?: boolean;
  onSave: () => void;
  onSaveAndNew?: () => void;
  onCancel: () => void;
}

export function FormPage({
  title,
  description,
  tabs,
  activeTab,
  onTabChange,
  dirty,
  saving = false,
  onSave,
  onSaveAndNew,
  onCancel,
}: FormPageProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  // Пази от напускане вътре в панела и от бутона „Назад“ на браузъра.
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      dirty && currentLocation.pathname !== nextLocation.pathname,
  );

  // Пази от презареждане и затваряне на раздела. Браузърът показва
  // собствен текст — нашият не може да го замени.
  useEffect(() => {
    if (!dirty) {
      return;
    }

    function predNapuskane(event: BeforeUnloadEvent) {
      event.preventDefault();
    }

    window.addEventListener('beforeunload', predNapuskane);

    return () => window.removeEventListener('beforeunload', predNapuskane);
  }, [dirty]);

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (blocker.state === 'blocked' && !node.open) {
      node.showModal();
    }

    if (blocker.state !== 'blocked' && node.open) {
      node.close();
    }
  }, [blocker.state]);

  const current = tabs.find((tab) => tab.id === activeTab) ?? tabs[0];

  return (
    <section className="forma">
      <header className="forma__glava">
        <div>
          <h1 className="forma__zaglavie">{title}</h1>
          {description && <p className="forma__opisanie">{description}</p>}
        </div>
        {dirty && <span className="forma__znak">Незаписани промени</span>}
      </header>

      <div className="forma__tabove" role="tablist" aria-label="Раздели на формата">
        {tabs.map((tab) => (
          <button
            key={tab.id}
            type="button"
            role="tab"
            id={`tab-${tab.id}`}
            aria-selected={tab.id === current?.id}
            aria-controls={`panel-${tab.id}`}
            className={tab.id === current?.id ? 'forma__tab forma__tab--akt' : 'forma__tab'}
            onClick={() => onTabChange(tab.id)}
          >
            {tab.label}
            {tab.errors ? (
              <span className="forma__tochka" title={`${tab.errors} грешки`}>
                {tab.errors}
              </span>
            ) : null}
          </button>
        ))}
      </div>

      {current && (
        <div
          className="forma__panel"
          role="tabpanel"
          id={`panel-${current.id}`}
          aria-labelledby={`tab-${current.id}`}
        >
          {current.content}
        </div>
      )}

      <footer className="forma__lenta">
        <button type="button" className="forma__but forma__but--glaven" disabled={saving} onClick={onSave}>
          {saving ? 'Записване…' : 'Запази'}
        </button>

        {onSaveAndNew && (
          <button type="button" className="forma__but" disabled={saving} onClick={onSaveAndNew}>
            Запази и нов
          </button>
        )}

        <button type="button" className="forma__but forma__but--tih" disabled={saving} onClick={onCancel}>
          Отказ
        </button>
      </footer>

      <dialog
        ref={dialogRef}
        className="forma__dialog"
        onCancel={() => blocker.reset?.()}
      >
        <h2>Имаш незаписани промени</h2>
        <p>Ако излезеш сега, промените по тази форма се губят.</p>

        <div className="forma__dialog-butoni">
          <button type="button" className="forma__but forma__but--glaven" onClick={() => blocker.reset?.()}>
            Остани
          </button>
          <button type="button" className="forma__but forma__but--tih" onClick={() => blocker.proceed?.()}>
            Излез без запис
          </button>
        </div>
      </dialog>
    </section>
  );
}