import type { MenuEntry } from '../../api/navigation';
import { PenTrio } from './PenTrio';
import './MegaMenu.css';

interface MegaMenuProps {
  entry: MenuEntry;
  open: boolean;
  onMouseEnter: () => void;
  onMouseLeave: () => void;
}

export function MegaMenu({ entry, open, onMouseEnter, onMouseLeave }: MegaMenuProps) {
  const isCards = entry.cards.length > 0;

  // Докато няма истински категории и филтри (Етап 7), всички връзки в панела
  // водят към самата категория. Адресът е истински, не „#“.
  const base = `/kategoriya/${entry.id}`;

  const innerClass = [
    'megainner',
    'wrap',
    isCards ? 'cards' : '',
    entry.spot ? 'has-spot' : '',
    entry.promo ? 'has-promo' : '',
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <div
      className="mega"
      id={`mega-${entry.id}`}
      hidden={!open}
      aria-label={entry.label}
      onMouseEnter={onMouseEnter}
      onMouseLeave={onMouseLeave}
    >
      <div className={innerClass}>
        {isCards
          ? entry.cards.map((card, index) => (
              <div className="megacard" key={card.name}>
                <PenTrio index={index} />
                <a className="cname" href={base}>
                  {card.name}
                </a>
                <a className="call" href={base} aria-label={`Виж всички от колекция ${card.name}`}>
                  Виж всички
                </a>
              </div>
            ))
          : (
              <>
                {entry.columns.map((column) => (
                  <div className="megacol" key={column.title}>
                    {/* заглавията на рубриките са реални връзки към родителска категория */}
                    <a className="parent" href={base}>
                      {column.title} →
                    </a>
                    <div className="megalist">
                      {column.items.map((item) => (
                        <a href={base} key={item}>
                          {item}
                        </a>
                      ))}
                    </div>
                  </div>
                ))}

                {(entry.quick.length > 0 || entry.allLabel) && (
                  <div className="megaquick">
                    {entry.quick.map((item) => (
                      <a href={base} key={item}>
                        {item}
                      </a>
                    ))}
                    {entry.allLabel && (
                      <a className="all" href={base}>
                        {entry.allLabel} →
                      </a>
                    )}
                  </div>
                )}

                {entry.spot && (
                  <div className="megaspot">
                    <span className="tag">{entry.spot.tag}</span>
                    <a className="sph" href={base}>
                      Снимка на продукта
                      {entry.spot.badge && <span className="sbadge">{entry.spot.badge}</span>}
                    </a>
                    <a className="nm" href={base}>
                      {entry.spot.name}
                    </a>
                    <p className="pr">
                      {entry.spot.price}
                      {entry.spot.oldPrice && <s>{entry.spot.oldPrice}</s>}
                    </p>
                    <a className="go" href={base}>
                      {entry.spot.cta} →
                    </a>
                  </div>
                )}

                {entry.promo && (
                  <div className="megapromo">
                    <span className="tag">{entry.promo.tag}</span>
                    <div className="art">
                      <svg
                        viewBox="0 0 120 112"
                        fill="none"
                        stroke="currentColor"
                        strokeWidth={2.4}
                        strokeLinecap="round"
                        strokeLinejoin="round"
                        aria-hidden="true"
                      >
                        <circle cx="60" cy="30" r="15" />
                        <path d="M18 104 C24 76 42 64 60 64 C78 64 96 76 102 104" />
                        <path d="M52 66 L60 82 L68 66" />
                        <line x1="41" y1="82" x2="44" y2="96" />
                        <line x1="45" y1="81" x2="48" y2="95" />
                      </svg>
                      <span>Снимка: мъж с премиум писалка</span>
                    </div>
                    <a className="go2" href={base}>
                      {entry.promo.cta}
                    </a>
                  </div>
                )}
              </>
            )}
      </div>

      {isCards && entry.allLabel && (
        <div className="megacards-all">
          <a href={base}>{entry.allLabel} →</a>
        </div>
      )}
    </div>
  );
}