import { useEffect, useRef } from 'react';
import { useBlocker } from 'react-router';

// Диалогът и бутоните в него са `forma__*`: един и същ въпрос навсякъде, и на
// екран, който не минава през шаблона за форма.
import './templates/FormPage.css';

/**
 * Пита преди излизане, докато има незаписани промени.
 *
 * Помни последното рендиране. Затова след запис или изтриване преходът тръгва
 * от ефект, когато `dirty` вече е паднало, а не направо от отговора на сървъра:
 * иначе пазачът спира и него (Д21).
 */
export function PazachNaPromenite({ dirty }: { dirty: boolean }) {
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

  return (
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
  );
}
