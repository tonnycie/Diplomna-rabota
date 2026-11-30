/* Примерни данни за трите шаблона. В Етап 5 този файл изчезва и на
   негово място идват заявки към API-то. */

export interface DemoProdukt {
  id: string;
  sku: string;
  name: string;
  category: string;
  price: number;
  stock: number;
  status: 'Публикуван' | 'Чернова' | 'Скрит';
  description: string;
  slug: string;
  updatedAt: string;
}

export const DEMO_PRODUKTI: DemoProdukt[] = [
  { id: '1', sku: 'MK-001', name: 'Писалка Монограм Класик, черна', category: 'Писалки', price: 86, stock: 14, status: 'Публикуван', description: 'Класическа писалка с черен лакиран корпус и стоманено перо. Подходяща за ежедневно писане и за подарък.', slug: 'pisalka-monogram-klasik-cherna', updatedAt: '2026-11-24' },
  { id: '2', sku: 'MR-002', name: 'Писалка Монограм Ретро, бордо', category: 'Писалки', price: 142, stock: 3, status: 'Публикуван', description: 'Корпус в бордо с месингови детайли. Перото е средно, с мек ход.', slug: 'pisalka-monogram-retro-bordo', updatedAt: '2026-11-19' },
  { id: '3', sku: 'MK-010', name: 'Комплект Монограм: писалка, мастило и кутия', category: 'Комплекти', price: 112, stock: 0, status: 'Скрит', description: 'Подаръчен комплект с писалка Монограм Класик, шише мастило 50 ml и дървена кутия.', slug: 'komplekt-monogram', updatedAt: '2026-11-11' },
  { id: '4', sku: 'AG-100', name: 'Писалка Атлас Голд, 14К перо', category: 'Писалки', price: 348, stock: 2, status: 'Публикуван', description: 'Връх на серията Атлас. Перо от 14-каратово злато, ръчно шлифовано.', slug: 'pisalka-atlas-gold', updatedAt: '2026-11-27' },
  { id: '5', sku: 'AD-101', name: 'Писалка Атлас Джобна, компактна', category: 'Писалки', price: 64, stock: 21, status: 'Публикуван', description: 'Къс корпус, който се удължава с капачката. За бележник в джоба.', slug: 'pisalka-atlas-dzhobna', updatedAt: '2026-11-20' },
  { id: '6', sku: 'PS-200', name: 'Писалка Полунощ Старт, за начинаещи', category: 'Писалки', price: 23.8, stock: 48, status: 'Чернова', description: 'Лека писалка с широко перо — прощава грешки в захвата.', slug: 'pisalka-polunosht-start', updatedAt: '2026-11-28' },
  { id: '7', sku: 'YU-250', name: 'Писалка Юбилей 25, номерирана', category: 'Писалки', price: 420, stock: 1, status: 'Публикуван', description: 'Ограничена серия от 250 броя, всяка с гравиран номер.', slug: 'pisalka-yubiley-25', updatedAt: '2026-10-30' },
  { id: '8', sku: 'AN-300', name: 'Мастило Aurelia Nocturne, 50 ml', category: 'Мастила', price: 19.43, stock: 36, status: 'Публикуван', description: 'Тъмносиньо мастило с лек виолетов оттенък. Водоустойчиво след изсъхване.', slug: 'mastilo-aurelia-nocturne', updatedAt: '2026-11-22' },
  { id: '9', sku: 'AP-310', name: 'Патрончета Aurelia, 10 броя', category: 'Консумативи', price: 7.16, stock: 120, status: 'Публикуван', description: 'Стандартни международни патрончета. Съвместими с всички писалки Перо.', slug: 'patroncheta-aurelia', updatedAt: '2026-11-15' },
  { id: '10', sku: 'AK-320', name: 'Кожен калъф Aurelia', category: 'Аксесоари', price: 29.66, stock: 9, status: 'Чернова', description: 'Калъф за две писалки от телешка кожа с велурена подплата.', slug: 'kozhen-kalaf-aurelia', updatedAt: '2026-11-26' },
];

export function namieriProdukt(id: string | undefined): DemoProdukt | undefined {
  return DEMO_PRODUKTI.find((produkt) => produkt.id === id);
}