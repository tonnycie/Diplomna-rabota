import { VizualenRedaktor } from '../components/VizualenRedaktor';
import { kamProdukt } from '../vitrina';
import { ProduktDanni } from './ProduktDanni';
import { ProduktRedaktiraneLenta } from './ProduktRedaktiraneLenta';
import { ProduktSekciya } from './ProduktSekciya';
import '../components/templates/FormPage.css';
import './ProduktRedaktirane.css';

interface ProduktRedaktiraneProps {
  /** Нов продукт, и при дублиране: още няма какво да се редактира. */
  isNew?: boolean;
}

/**
 * „Редактиране на продукт“, засега само структура (Р194): страницата не чете, не
 * записва и нищо в нея не се кликва. Функциите идват една по една, всяка със
 * своя задача, от старата форма в `ProduktForm.tsx`.
 */
export function ProduktRedaktirane({ isNew = false }: ProduktRedaktiraneProps) {
  return (
    <div className="prod-strana">
      <header className="prod-strana__glava">
        <h1 className="prod-strana__zaglavie">
          {isNew ? 'Добавяне на нов продукт' : 'Редактиране на продукт'}
        </h1>

        {/* При нов продукт бутонът би водил към същата страница. */}
        {!isNew && (
          <button type="button" className="prod-strana__hapche" inert>
            Добавяне на нов продукт
          </button>
        )}
      </header>

      <div className="prod-strana__koloni">
        <div className="prod-strana__lyavo">
          <div className="prod-strana__ime" inert>
            <label className="sr" htmlFor="ime-na-produkta">
              Име на продукта
            </label>
            <input
              id="ime-na-produkta"
              className="forma__vhod prod-strana__ime-pole"
              type="text"
              placeholder="Име на продукта"
            />

            <p className="prod-strana__adres">
              Постоянна връзка:
              {/* Без `href`: още няма адрес, към който да води. */}
              <a className="prod-strana__link">{kamProdukt('…')}</a>
              <button type="button" className="prod-strana__hapche prod-strana__hapche--malko">
                Редактиране
              </button>
            </p>
          </div>

          <ProduktSekciya title="Описание на продукта">
            <div className="prod-strana__telo">
              <VizualenRedaktor label="Описание на продукта" tall showFooter />
            </div>
          </ProduktSekciya>

          <ProduktSekciya title="Кратко описание на продукта">
            <div className="prod-strana__telo">
              <VizualenRedaktor label="Кратко описание на продукта" />
            </div>
          </ProduktSekciya>

          {/* Само заглавието: на образеца секцията е свита и съдържанието ѝ не се
              вижда. */}
          <ProduktSekciya title="SEO" />

          <ProduktDanni />
        </div>

        <ProduktRedaktiraneLenta />
      </div>
    </div>
  );
}
