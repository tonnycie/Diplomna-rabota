import type { ReactNode } from 'react';

interface ProduktSekciyaProps {
  title: string;
  /** Елемент на реда на заглавието, вдясно от него. */
  titleExtra?: ReactNode;
  /** Проработила е, цяла или отчасти: тогава `inert` е по елементите вътре. */
  active?: boolean;
  children?: ReactNode;
}

/**
 * Една секция от страницата на продукта.
 *
 * `inert` спира клика, писането и Tab, без да сменя вида (Р194). Стои на всяка
 * секция, а не на цялата страница, за да се маха само от тази, която проработи.
 */
export function ProduktSekciya({
  title,
  titleExtra,
  active = false,
  children,
}: ProduktSekciyaProps) {
  return (
    <section className="prod-strana__sekciya" inert={!active}>
      <div className="prod-strana__sekciya-glava">
        <h2>{title}</h2>
        {titleExtra}
      </div>

      {children}
    </section>
  );
}
