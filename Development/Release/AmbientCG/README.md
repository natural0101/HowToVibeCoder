# Отделка офиса: ambientCG

13.12.2026. Сверены только шесть наборов ниже. [Издатель](https://docs.ambientcg.com/license/) относит загружаемые материалы к [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/), разрешает коммерческое использование и включение исходных файлов в игру. Указание автора необязательно.

| Папка в Assets/Textures/PBR_2026 | Оригинал 2K-JPG |
|---|---|
| BrushedMetal | [Metal064](https://ambientcg.com/a/Metal064) |
| FloorTile | [Tiles141](https://ambientcg.com/a/Tiles141) |
| OfficeCarpet | [Carpet016](https://ambientcg.com/a/Carpet016) |
| OfficeCeiling | [OfficeCeiling001](https://ambientcg.com/a/OfficeCeiling001) |
| WallPlaster | [Concrete034](https://ambientcg.com/a/Concrete034) |
| WalnutWood | [Wood099](https://ambientcg.com/a/Wood099) |

Для каждого ID взят только архив 2K-JPG из API ambientCG (full_json, include=downloadData). Файлы в проекте переименованы: Color, NormalGL и Roughness, у двух материалов ещё AmbientOcclusion → AO. Все 20 SHA-256 совпали с JPEG внутри оригинальных ZIP. Контрольные суммы вычислены при сверке, не являются цифровой подписью издателя. [Ведомость](sources.json) содержит ссылки, размер, SHA-256 каждого архива и соответствие файлов. Сами ZIP не входят в проект.

Из корня проекта, Python 3.11+: `python -B Development/Release/AmbientCG/check.py`. По умолчанию сверяет JPEG с ведомостью без сети. С параметром `--archives <каталог>` дополнительно проверяет шесть локальных ZIP и их содержимое, не распаковывая их на диск. Это проверка исходников, не перечень файлов итоговой игры. Для новых наборов и изменённых файлов нужно проверить источник заново.
