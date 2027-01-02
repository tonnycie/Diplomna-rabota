import { useId, useState } from 'react';
import { Link, useLocation } from 'react-router';

import { aktivenPat } from '../aktivenPat';
import type { NavItem } from '../navigation';
import { EtiketVMenyuto } from './EtiketVMenyuto';

interface MenyuGrupaProps {
  group: NavItem;
  /** Вече филтрираните по роля деца (на всички нива): групата не знае кой е влязъл. */
  items: NavItem[];
  /** Избрано е дете. Името на групата не го вика (виж AdminShell). */
  onSelect: () => void;
  /** Групата е вътре в подменю: по-дребният шрифт на децата, отстъпът идва от влагането. */
  pod?: boolean;
}

/** Пътищата на записа и на всичко под него: и внуците броят групата за „вътре“. */
function patishtaNaZapis(zapis: NavItem): string[] {
  return [zapis.path, ...(zapis.children ?? []).flatMap(patishtaNaZapis)];
}

/**
 * Запис от менюто с подменю (Р171). Името е ВРЪЗКА, стрелката е отделен бутон,
 * както в чекмеджето на витрината: името отваря екрана и разгъва, а стрелката
 * само разгъва и сгъва. Дете със свои деца е същата група, едно ниво навътре.
 */
export function MenyuGrupa({ group, items, onSelect, pod = false }: MenyuGrupaProps) {
  const { pathname } = useLocation();
  const idNaPodmenyu = useId();

  // Адресът на самата група също се брои: дете със същия адрес може да няма,
  // или да е скрито за ролята, а човекът пак е вътре.
  const patishta = [group.path, ...items.flatMap(patishtaNaZapis)];
  const aktiven = aktivenPat(pathname, patishta);
  const vatre = aktiven !== null;

  const [otvorena, setOtvorena] = useState(vatre);
  const [predishen, setPredishen] = useState(pathname);

  // Смяната на адреса разгъва само при ВЛИЗАНЕ в групата. От екран на екран
  // вътре в нея остава изборът на човека: сгъне ли я, отварянето на продукт
  // от списъка не бива да я разгъва наново.
  if (pathname !== predishen) {
    setPredishen(pathname);

    if (!vatre) {
      setOtvorena(false);
    } else if (aktivenPat(predishen, patishta) === null) {
      setOtvorena(true);
    }
  }

  // Кремавият фон е на един запис: на детето, а при сгъната група на името ѝ,
  // защото тогава нищо друго в менюто не показва къде сме.
  let klas = pod ? 'shell__link shell__link--pod' : 'shell__link';

  if (vatre) {
    klas += otvorena ? ' shell__link--roditel' : ' shell__link--active';
  }

  return (
    <div className="shell__grupa">
      <div className="shell__grupa-red">
        {/* Разгъва и самият клик, не само адресът: на `group.path` при сгъната
            група адресът не се сменя. */}
        <Link
          to={group.path}
          className={klas}
          aria-current={vatre && !otvorena ? 'true' : undefined}
          onClick={() => setOtvorena(true)}
        >
          <EtiketVMenyuto item={group} sgnata={!otvorena} />
        </Link>

        <button
          type="button"
          className={otvorena ? 'shell__strelka shell__strelka--otvorena' : 'shell__strelka'}
          aria-label={`Подменю на ${group.label}`}
          aria-expanded={otvorena}
          aria-controls={idNaPodmenyu}
          onClick={() => setOtvorena((predi) => !predi)}
        >
          <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none"
            stroke="currentColor" strokeWidth={2} strokeLinecap="round">
            <path d="M6 9l6 6 6-6" />
          </svg>
        </button>
      </div>

      <div className="shell__podmenyu" id={idNaPodmenyu} hidden={!otvorena}>
        {items.map((dete) => {
          // Група в групата (Р218): същият запис, едно ниво навътре. Отстъпът
          // идва от самото влагане на `.shell__podmenyu`. `onSelect` минава
          // към децата ѝ: чекмеджето се затваря при избор, както при простите.
          if (dete.children && dete.children.length > 0) {
            return (
              <MenyuGrupa
                key={dete.path}
                group={dete}
                items={dete.children}
                onSelect={onSelect}
                pod
              />
            );
          }

          const izbrano = dete.path === aktiven;

          return (
            <Link
              key={dete.path}
              to={dete.path}
              className={
                izbrano
                  ? 'shell__link shell__link--pod shell__link--active'
                  : 'shell__link shell__link--pod'
              }
              aria-current={izbrano ? 'page' : undefined}
              onClick={onSelect}
            >
              <EtiketVMenyuto item={dete} />
            </Link>
          );
        })}
      </div>
    </div>
  );
}
