import { useEffect, useRef, useState } from 'react';

import { TabEksport } from './TabEksport';
import { TabFidove } from './TabFidove';
import { TabImport } from './TabImport';

// Диалогът и табовете са по шаблона на прозореца за файлове; формите са
// общите на панела.
import '../templates/FormPage.css';
import '../ProzorecZaFaylove.css';
import './EksportImport.css';

export type EksportImportTab = 'eksport' | 'shabloni' | 'fidove' | 'import';

const TABOVE: { kod: EksportImportTab; etiket: string }[] = [
  { kod: 'eksport', etiket: 'Стандартен експорт' },
  { kod: 'shabloni', etiket: 'Други формати' },
  { kod: 'fidove', etiket: 'Динамични фидове' },
  { kod: 'import', etiket: 'Импорт' },
];

interface ProzorecProps {
  otvoren: boolean;

  /** С кой таб се отваря: „Експортиране“ и „Импортиране“ са два входа към едно място. */
  nachalenTab: EksportImportTab;
  onZatvori: () => void;
}

/**
 * Прозорецът „Експорт / Импорт“ (задача „Експорт/импорт“, Етап 4): един голям
 * поп-ъп с четири таба, по шаблона на прозореца за файлове. Отваря се от
 * „Продукти“ с бутоните „Експортиране“ и „Импортиране“.
 */
export function EksportImportProzorec({ otvoren, nachalenTab, onZatvori }: ProzorecProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [tab, setTab] = useState<EksportImportTab>(nachalenTab);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      setTab(nachalenTab);
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren, nachalenTab]);

  return (
    <dialog
      ref={dialogRef}
      className="pz-faylove ei-prozorec"
      aria-label="Експорт и импорт на продукти"
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">Експорт и импорт на продукти</h2>

        <button
          type="button"
          className="pz-faylove__zatvori"
          aria-label="Затваряне"
          onClick={onZatvori}
        >
          ×
        </button>
      </header>

      <div className="pz-faylove__tabove" role="tablist">
        {TABOVE.map((edin) => (
          <button
            key={edin.kod}
            type="button"
            role="tab"
            aria-selected={tab === edin.kod}
            className={
              tab === edin.kod ? 'pz-faylove__tab pz-faylove__tab--akt' : 'pz-faylove__tab'
            }
            onClick={() => setTab(edin.kod)}
          >
            {edin.etiket}
          </button>
        ))}
      </div>

      <div className="ei-tyalo">
        {/* Табовете се монтират при отваряне на прозореца и ЖИВЕЯТ, докато е
            отворен: превключването не губи започнат импорт или нагласени
            колони. Скритият таб е само скрит. */}
        {otvoren && (
          <>
            <div hidden={tab !== 'eksport'}>
              <TabEksport rezhim="standarten" vidim={tab === 'eksport'} />
            </div>
            <div hidden={tab !== 'shabloni'}>
              <TabEksport rezhim="shabloni" vidim={tab === 'shabloni'} />
            </div>
            <div hidden={tab !== 'fidove'}>
              <TabFidove vidim={tab === 'fidove'} />
            </div>
            <div hidden={tab !== 'import'}>
              <TabImport vidim={tab === 'import'} />
            </div>
          </>
        )}
      </div>
    </dialog>
  );
}
