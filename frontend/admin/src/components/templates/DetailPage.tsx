import type { ReactNode } from 'react';
import { Link } from 'react-router';

import './DetailPage.css';
import './DetailPageTabove.css';

export type StatusTon = 'uspeh' | 'chakane' | 'greshka' | 'neutralen';

export interface DetailSection {
  id: string;
  title: string;
  content: ReactNode;
}

export interface DetailAction {
  label: string;
  onClick: () => void;
  variant?: 'glaven' | 'opasen';
}

export interface DetailHistoryItem {
  id: string;
  when: string;
  who: string;
  what: string;
}

interface DetailPageProps {
  backTo: string;
  backLabel: string;
  title: string;
  status: { label: string; tone: StatusTon };
  /** Кратки факти под заглавието — код, категория, дата. */
  meta?: ReactNode;
  sections: DetailSection[];
  actions?: DetailAction[];
  history?: DetailHistoryItem[];
  note?: string;

  /**
   * Секциите като ТАБОВЕ, не една под друга (Етап 13).
   *
   * Поръчката е първият детайл с четири равноправни изгледа: редовете и
   * сумите, клиентът, обработката и бележките. Една дълга страница би ги
   * подредила по важност, а те нямат такава подредба — човекът, който гледа
   * адреса, не гледа сумите в същия миг.
   *
   * Незадължително: другите детайли си остават със секции. Шаблон, който
   * налага табове на екран с две секции, прави кликане от четене.
   */
  tabbed?: boolean;
  activeTab?: string;
  onTabChange?: (id: string) => void;
}

export function DetailPage({
  backTo,
  backLabel,
  title,
  status,
  meta,
  sections,
  actions,
  history,
  note,
  tabbed = false,
  activeTab,
  onTabChange,
}: DetailPageProps) {
  const tekusht = sections.find((section) => section.id === activeTab) ?? sections[0];

  return (
    <article className="detayl">
      <Link to={backTo} className="detayl__nazad">
        ← {backLabel}
      </Link>

      <header className="detayl__glava">
        <h1 className="detayl__zaglavie">{title}</h1>
        <span className={`detayl__status detayl__status--${status.tone}`}>{status.label}</span>
      </header>

      {meta && <p className="detayl__meta">{meta}</p>}

      <div className="detayl__reshetka">
        <div className="detayl__osnovno">
          {tabbed ? (
            <>
              <div className="detayl__tabove" role="tablist" aria-label="Изгледи на записа">
                {sections.map((section) => (
                  <button
                    key={section.id}
                    type="button"
                    role="tab"
                    id={`detayl-tab-${section.id}`}
                    aria-selected={section.id === tekusht?.id}
                    aria-controls={`detayl-panel-${section.id}`}
                    className={
                      section.id === tekusht?.id
                        ? 'detayl__tab detayl__tab--akt'
                        : 'detayl__tab'
                    }
                    onClick={() => onTabChange?.(section.id)}
                  >
                    {section.title}
                  </button>
                ))}
              </div>

              {tekusht && (
                <section
                  className="detayl__sekciya"
                  role="tabpanel"
                  id={`detayl-panel-${tekusht.id}`}
                  aria-labelledby={`detayl-tab-${tekusht.id}`}
                >
                  {tekusht.content}
                </section>
              )}
            </>
          ) : (
            sections.map((section) => (
              <section key={section.id} className="detayl__sekciya">
                <h2 className="detayl__podzaglavie">{section.title}</h2>
                {section.content}
              </section>
            ))
          )}
        </div>

        <aside className="detayl__strana">
          {actions && actions.length > 0 && (
            <div className="detayl__karta">
              <h2 className="detayl__podzaglavie">Действия</h2>

              {note && (
                <p className="detayl__belezhka" role="status">
                  {note}
                </p>
              )}

              <div className="detayl__deystviya">
                {actions.map((action) => (
                  <button
                    key={action.label}
                    type="button"
                    className={
                      action.variant
                        ? `detayl__but detayl__but--${action.variant}`
                        : 'detayl__but'
                    }
                    onClick={action.onClick}
                  >
                    {action.label}
                  </button>
                ))}
              </div>
            </div>
          )}

          {history && history.length > 0 && (
            <div className="detayl__karta">
              <h2 className="detayl__podzaglavie">История</h2>

              <ol className="detayl__istoriya">
                {history.map((item) => (
                  <li key={item.id} className="detayl__sabitie">
                    <span className="detayl__kakvo">{item.what}</span>
                    <span className="detayl__koga">
                      {item.when} · {item.who}
                    </span>
                  </li>
                ))}
              </ol>
            </div>
          )}
        </aside>
      </div>
    </article>
  );
}

/** Ред „етикет — стойност“ вътре в секция. */
export function DetailRed({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="detayl__red">
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}