# pip install python-docx
from docx import Document
from docx.shared import Pt
import itertools

def kmap_to_dnf(grid, use_star_for_and=False):
    """
    grid: список из 16 элементов (0, 1, '*') в порядке строк карты Карно
    use_star_for_and: если True, в формуле используется '*' вместо '∧'
    """
    if len(grid) != 16:
        raise ValueError("Нужно ровно 16 значений (4x4)")

    # Преобразуем '*' в 1 для поиска групп, но запоминаем позиции don't care
    kmap = [1 if v == '*' or v == 1 else 0 for v in grid]
    dont_cares = {i for i, v in enumerate(grid) if v == '*'}

    # Координаты клетки (строка, столбец) для индекса 0..15
    def idx_to_rc(i):
        return divmod(i, 4)

    # Предопределённые группы для 4-переменной карты (индексы клеток)
    # Формат: (названия переменных, список индексов)
    groups_def = [
        # Группы по 8
        ("x2", [0,1,2,3,4,5,6,7]), ("¬x2", [8,9,10,11,12,13,14,15]),
        ("x1", [0,1,2,3,8,9,10,11]), ("¬x1", [4,5,6,7,12,13,14,15]),
        ("x4", [0,1,4,5,8,9,12,13]), ("¬x4", [2,3,6,7,10,11,14,15]),
        ("x3", [0,2,4,6,8,10,12,14]), ("¬x3", [1,3,5,7,9,11,13,15]),
        # Группы по 4 (строки)
        ("¬x1¬x2", [0,1,2,3]), ("x1¬x2", [8,9,10,11]),
        ("¬x1x2", [4,5,6,7]), ("x1x2", [12,13,14,15]),
        # Группы по 4 (столбцы)
        ("¬x3¬x4", [0,4,8,12]), ("x3¬x4", [2,6,10,14]),
        ("x3x4", [3,7,11,15]), ("¬x3x4", [1,5,9,13]),
        # Квадраты 2x2
        ("¬x2¬x4", [0,2,8,10]), ("x2¬x4", [4,6,12,14]),
        ("x2x4", [5,7,13,15]), ("¬x2x4", [1,3,9,11]),
        ("¬x2¬x3", [0,1,8,9]), ("x2¬x3", [4,5,12,13]),
        ("x2x3", [6,7,14,15]), ("¬x2x3", [2,3,10,11]),
        ("¬x1¬x4", [0,1,4,5]), ("x1¬x4", [8,9,12,13]),
        ("x1x4", [10,11,14,15]), ("¬x1x4", [2,3,6,7]),
        # Группы по 2 (вертикальные)
        ("¬x1¬x2¬x3", [0,4]), ("x1¬x2¬x3", [8,12]),
        ("¬x1x2¬x3", [2,6]), ("x1x2¬x3", [10,14]),
        ("¬x1¬x2x3", [1,5]), ("x1¬x2x3", [9,13]),
        ("¬x1x2x3", [3,7]), ("x1x2x3", [11,15]),
        # Группы по 2 (горизонтальные)
        ("¬x1¬x2¬x4", [0,2]), ("x1¬x2¬x4", [8,10]),
        ("¬x1x2¬x4", [4,6]), ("x1x2¬x4", [12,14]),
        ("¬x1¬x2x4", [1,3]), ("x1¬x2x4", [9,11]),
        ("¬x1x2x4", [5,7]), ("x1x2x4", [13,15]),
    ]

    # Фильтруем группы: оставляем только те, где ВСЕ клетки == 1 или == '*'
    valid_groups = []
    for term, indices in groups_def:
        if all(kmap[i] == 1 for i in indices):
            valid_groups.append((term, indices))

    # Жадное покрытие: выбираем группы, покрывающие максимальное количество ещё не покрытых единиц
    covered = set()
    selected_terms = []

    # Сортируем по размеру группы (убывание)
    valid_groups.sort(key=lambda x: len(x[1]), reverse=True)

    while covered != {i for i, v in enumerate(grid) if v == 1}:
        best_group = None
        best_new_covered = set()

        for term, indices in valid_groups:
            new_covered = {i for i in indices if i not in covered and grid[i] == 1}
            if new_covered and len(new_covered) > len(best_new_covered):
                best_new_covered = new_covered
                best_group = (term, indices)

        if best_group is None:
            break  # Не удалось покрыть все единицы (теоретически невозможно для корректной КК)

        term, indices = best_group
        covered.update(best_new_covered)
        selected_terms.append(term)

    # Форматируем формулу
    sep = " * " if use_star_for_and else " ∧ "
    formula = " ∨ ".join(f"({t})" for t in selected_terms) if selected_terms else "0"
    return formula

def save_to_word(formula, grid, filename="Karnaugh_DNF.docx"):
    doc = Document()
    doc.add_heading('Минимизация ДНФ с помощью карты Карно', level=1)

    doc.add_heading('1. Входная карта', level=2)
    table = doc.add_table(rows=5, cols=5, style='Table Grid')
    headers = ['x₁x₂ \\ x₃x₄', '00', '01', '11', '10']
    for c, h in enumerate(headers):
        table.cell(0, c).text = h

    row_labels = ['00', '01', '11', '10']
    for r in range(4):
        table.cell(r+1, 0).text = row_labels[r]
        for c in range(4):
            table.cell(r+1, c+1).text = str(grid[r*4 + c])

    doc.add_heading('2. Результат', level=2)
    p = doc.add_paragraph()
    p.add_run('Минимальная ДНФ: ').bold = True
    p.add_run(formula).bold = True

    doc.add_paragraph()
    doc.add_paragraph('Примечание: символ "*" во входных данных трактуется как "don\'t care" (безразличное состояние). При выводе формулы можно использовать "*" вместо символа "∧", задав use_star_for_and=True.')

    doc.save(filename)
    print(f"✅ Файл '{filename}' сохранён.")

# === ПРИМЕР ИСПОЛЬЗОВАНИЯ ===
if __name__ == "__main__":
    # Ввод: 16 значений в порядке строк карты Карно
    # Можно использовать '0', '1', '*'
    kmap_input = [
        0, 1, 0, '*',
        '*', 0, 0, 0,
        1, '*', 1, 1,
        0, 1, 1, 0
    ]

    # Получаем ДНФ (по умолчанию с символом ∧)
    dnf = kmap_to_dnf(kmap_input, use_star_for_and=False)
    print(f"📝 ДНФ: {dnf}")

    # Сохраняем в Word
    save_to_word(dnf, kmap_input)