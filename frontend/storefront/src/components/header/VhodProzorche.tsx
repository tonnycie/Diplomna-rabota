import { useCallback, useEffect, useRef, useState } from 'react';

import type { Adres } from '../../adres';
import { useVhodat } from '../../auth/Vhodat';
import { Vrazka } from '../../navigaciya';
import { VhodForma } from '../profil/VhodForma';
import { IconProfile } from '../icons';
import './VhodProzorche.css';

/**
 * Профилната иконка в хедъра + попъпът за вход (решение 11).
 *
 * За излязъл посетител посочването ИЛИ фокусът отваря попъп с формата за
 * вход, а страницата под хедъра леко притъмнява; кликът води към /vhod.
 * За влязъл нищо не се променя — връзка към /profil, без попъп. Докато
 * състоянието е „зарежда“, попъп няма: иначе мига при всяко презареждане.
 * На ≤860 px попъпът не съществува — кликът води към /vhod.
 */
export function VhodProzorche({ adres }: { adres: Adres }) {
  const { sastoyanie, potrebitel } = useVhodat();

  const [otvoren, setOtvoren] = useState(false);
  const [tesen, setTesen] = useState(
    () => window.matchMedia('(max-width: 860px)').matches,
  );

  const obvivkaRef = useRef<HTMLDivElement>(null);
  const vrazkaRef = useRef<HTMLAnchorElement>(null);

  // Кратка пауза при излизане на мишката: пътят от иконката до формата
  // минава през процеп и без нея попъпът се затваря по средата на пътя.
  const zatvaryane = useRef<number | null>(null);

  const izlyazal = sastoyanie === 'izlyazal';
  const imaPopup = izlyazal && !tesen;

  useEffect(() => {
    const zapitvane = window.matchMedia('(max-width: 860px)');

    function sinhronizirai(sabitie: MediaQueryListEvent) {
      setTesen(sabitie.matches);

      if (sabitie.matches) {
        setOtvoren(false);
      }
    }

    zapitvane.addEventListener('change', sinhronizirai);
    return () => zapitvane.removeEventListener('change', sinhronizirai);
  }, []);

  const zatvoriSled = useCallback(() => {
    zatvaryane.current = window.setTimeout(() => setOtvoren(false), 140);
  }, []);

  const otkazhiZatvaryane = useCallback(() => {
    if (zatvaryane.current !== null) {
      window.clearTimeout(zatvaryane.current);
      zatvaryane.current = null;
    }
  }, []);

  const otvori = useCallback(() => {
    otkazhiZatvaryane();

    if (imaPopup) {
      setOtvoren(true);
    }
  }, [imaPopup, otkazhiZatvaryane]);

  // Esc затваря и връща фокуса на иконката (моделът на SearchBox).
  useEffect(() => {
    if (!otvoren) {
      return;
    }

    function naKlavish(sabitie: KeyboardEvent) {
      if (sabitie.key === 'Escape') {
        setOtvoren(false);
        vrazkaRef.current?.focus();
      }
    }

    // Клик извън обвивката затваря — включително върху затъмнението.
    function naKlik(sabitie: MouseEvent) {
      if (obvivkaRef.current && !obvivkaRef.current.contains(sabitie.target as Node)) {
        setOtvoren(false);
      }
    }

    document.addEventListener('keydown', naKlavish);
    document.addEventListener('mousedown', naKlik);

    return () => {
      document.removeEventListener('keydown', naKlavish);
      document.removeEventListener('mousedown', naKlik);
    };
  }, [otvoren]);

  // Излизането на фокуса от обвивката също затваря (без да мести фокус).
  function naFokusNavan(sabitie: React.FocusEvent<HTMLDivElement>) {
    if (!obvivkaRef.current?.contains(sabitie.relatedTarget as Node)) {
      setOtvoren(false);
    }
  }

  return (
    <div
      ref={obvivkaRef}
      className="vhodp"
      onMouseEnter={otvori}
      onMouseLeave={zatvoriSled}
      onFocus={otvori}
      onBlur={naFokusNavan}
    >
      <Vrazka
        adres={adres}
        // Кликът на излязъл води направо към страницата за вход (решение 11);
        // за влязъл (и докато се проверява сесията) — към профила, както досега.
        kam={izlyazal ? '/vhod' : '/profil'}
        className="act tap"
        aria-haspopup={imaPopup ? 'dialog' : undefined}
        aria-expanded={imaPopup ? otvoren : undefined}
        ref={vrazkaRef}
      >
        <IconProfile />
        <span>
          {sastoyanie === 'vlyazal' ? (potrebitel?.firstName ?? 'Профил') : 'Профил'}
        </span>
      </Vrazka>

      {otvoren && imaPopup && (
        <>
          {/* Затъмнението стои ПОД хедъра по z-index: хедърът остава светъл. */}
          <div className="vhodp__zatamnenie" aria-hidden="true" />

          <div className="vhodp__panel" role="dialog" aria-label="Вход">
            <div className="vhodp__red">
              <span className="vhodp__zaglavie">Вход</span>
              {/* Обикновена връзка: адресът с котва се рендира от сървъра, а
                  котвата сваля страницата до дясната част — регистрацията. */}
              <a className="vhodp__sazdavane" href="/vhod#registraciya">
                Създаване на акаунт
              </a>
            </div>

            <hr className="vhodp__cherta" />

            <VhodForma
              onUspeh={() => {
                setOtvoren(false);
                vrazkaRef.current?.focus();
              }}
            />
          </div>
        </>
      )}
    </div>
  );
}
