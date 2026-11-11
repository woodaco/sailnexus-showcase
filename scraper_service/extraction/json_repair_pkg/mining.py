"""Mining LLM array structures into flat schema fields."""

import re
from typing import Any, Dict

from .helpers import (
    _parse_tank_capacity,
    _parse_hp,
    _parse_dimension_ft,
    _is_empty,
)


def _mine_arrays_for_fields(data: Dict[str, Any]) -> Dict[str, Any]:
    """
    Mine LLM array structures (features, equipment lists, notes) for flat fields
    the schema expects. Also applies camelCase→snake_case aliasing for top-level keys.

    This function bridges the gap between rich LLM extraction output (arrays of dicts)
    and the flat field schema expected by the .NET backend.
    """

    # ── a) CamelCase → snake_case field alias mapping (top-level keys only) ──
    FIELD_ALIASES = {
        'lengthOverall': 'length',
        'nominalLength': 'length',
        'maxBridgeClearance': 'bridge_clearance',
        'freshWaterTanks': 'water_capacity',
        'fuelTanks': 'fuel_capacity',
        'holdingTanks': 'holding_tank_capacity',
        'priceReduction': 'price_status',
        'class': 'boat_class',
        'hullMaterial': 'hull_material',
        'hullType': 'boat_class',
        'fuelType': 'fuel_type',
        'engineHours': 'engine_hours',
        'totalPower': 'total_power',
        'engineInfo': 'engine_info',
        'boatType': 'boat_type',
        'boatClass': 'boat_class',
        'sellerName': 'seller_name',
        'sellerType': 'seller_type',
        'listingUrl': 'listing_url',
        'listingId': 'listing_id',
        'mainImageUrl': 'main_image_url',
        'imageUrls': 'image_urls',
        'imageCount': 'image_count',
        'priceCurrency': 'price_currency',
        'priceStatus': 'price_status',
        'sourceSite': 'source_site',
        'keelType': 'keel_type',
        'rigType': 'rig_type',
        'cruisingSpeed': 'cruising_speed',
        'maxSpeed': 'max_speed',
    }

    # Tank alias fields need parsing, dimension alias fields need parsing
    TANK_FIELDS = {'water_capacity', 'fuel_capacity', 'holding_tank_capacity'}
    DIMENSION_FIELDS = {'length', 'beam', 'draft', 'bridge_clearance'}

    for camel_key, snake_key in FIELD_ALIASES.items():
        if camel_key in data and _is_empty(data.get(snake_key)):
            raw_val = data[camel_key]
            if _is_empty(raw_val):
                continue
            if snake_key in TANK_FIELDS:
                parsed = _parse_tank_capacity(raw_val)
                if parsed is not None:
                    data[snake_key] = parsed
            elif snake_key in DIMENSION_FIELDS:
                parsed = _parse_dimension_ft(raw_val)
                if parsed is not None:
                    data[snake_key] = parsed
            else:
                data[snake_key] = raw_val

    # ── b) Mine features and equipment arrays for scalar fields ──
    ARRAY_KEYS = [
        'features', 'mechanicalEquipment', 'mechanical_equipment',
        'navigationSystems', 'navigation_systems',
        'safetyEquipment', 'safety_equipment',
        'additionalEquipment', 'additional_equipment',
        'galleyEquipment', 'galley_equipment',
        'deckAndHullEquipment', 'deck_and_hull_equipment',
        'accommodations', 'interior',
    ]

    for arr_key in ARRAY_KEYS:
        arr = data.get(arr_key)
        if not isinstance(arr, list):
            continue

        for item in arr:
            if not isinstance(item, dict):
                # String items — mine text for accommodations
                if isinstance(item, str):
                    _mine_text_for_accommodations(data, item)
                continue

            # Engine data extraction
            item_type = str(item.get('type', '') or '').lower()
            is_engine = item_type in ('inboard', 'outboard', 'engine', 'diesel', 'gasoline') or \
                        any(k in item for k in ('engineHours', 'engine_hours', 'fuelType', 'fuel_type', 'power', 'hp'))

            if is_engine or arr_key in ('features',):
                # engine_hours
                for eh_key in ('engineHours', 'engine_hours', 'hours'):
                    eh_val = item.get(eh_key)
                    if eh_val is not None and _is_empty(data.get('engine_hours')):
                        try:
                            data['engine_hours'] = int(float(str(eh_val)))
                        except (ValueError, TypeError):
                            pass

                # fuel_type
                for ft_key in ('fuelType', 'fuel_type', 'fuel'):
                    ft_val = item.get(ft_key)
                    if ft_val and _is_empty(data.get('fuel_type')):
                        ft_str = str(ft_val).strip().lower()
                        if ft_str in ('diesel', 'gasoline', 'electric', 'hybrid', 'gas', 'petrol'):
                            if ft_str in ('gas', 'petrol'):
                                ft_str = 'gasoline'
                            data['fuel_type'] = ft_str

                # total_power from power/hp
                for hp_key in ('power', 'hp', 'horsepower', 'totalPower', 'total_power'):
                    hp_val = item.get(hp_key)
                    if hp_val is not None and _is_empty(data.get('total_power')):
                        parsed = _parse_hp(hp_val)
                        if parsed:
                            data['total_power'] = parsed

                # engine_info from make + model
                if _is_empty(data.get('engine_info')):
                    e_make = item.get('make', '') or ''
                    e_model = item.get('model', '') or ''
                    if e_make or e_model:
                        engine_str = f"{e_make} {e_model}".strip()
                        if engine_str and item_type in ('inboard', 'outboard', 'engine', 'diesel', 'gasoline', ''):
                            data['engine_info'] = engine_str

            # Mine text descriptions in item values
            for val in item.values():
                if isinstance(val, str):
                    _mine_text_for_accommodations(data, val)

            # Hull / keel info
            desc = str(item.get('description', '') or item.get('name', '') or '').lower()
            if _is_empty(data.get('keel_type')):
                keel_match = re.search(
                    r'(modified\s*fin\s*keel|fin\s*keel|full\s*keel|wing\s*keel|bulb\s*keel|'
                    r'lifting\s*keel|twin\s*keel|long\s*keel|encapsulated\s*keel|'
                    r'centerboard|daggerboard|shoal\s*draft|deep\s*draft|modified\s*fin)',
                    desc, re.IGNORECASE
                )
                if keel_match:
                    data['keel_type'] = keel_match.group(1).strip().lower()

            if _is_empty(data.get('hull_material')):
                mat_match = re.search(
                    r'\b(fiberglass|fibreglass|grp|composite|aluminum|aluminium|steel|wood|wooden|carbon\s*fiber)\b',
                    desc, re.IGNORECASE
                )
                if mat_match:
                    data['hull_material'] = mat_match.group(1).strip().lower()

    # ── c) Mine equipment arrays into plain list[str] ──
    equipment_items: list = []
    electronics_items: list = []
    safety_items: list = []

    EQUIPMENT_ARRAY_KEYS = {
        'mechanicalEquipment', 'mechanical_equipment',
        'additionalEquipment', 'additional_equipment',
        'deckAndHullEquipment', 'deck_and_hull_equipment',
    }
    ELECTRONICS_ARRAY_KEYS = {
        'navigationSystems', 'navigation_systems',
    }
    SAFETY_ARRAY_KEYS = {
        'safetyEquipment', 'safety_equipment',
    }

    def _add_mined_item(target: list, raw: Any) -> None:
        if isinstance(raw, dict):
            desc = raw.get('description') or raw.get('name') or raw.get('item') or raw.get('value')
            if desc:
                text = str(desc).strip()
                if text:
                    target.append(text)
        elif isinstance(raw, str):
            text = raw.strip()
            if text:
                target.append(text)

    for keys, target_list in [
        (EQUIPMENT_ARRAY_KEYS, equipment_items),
        (ELECTRONICS_ARRAY_KEYS, electronics_items),
        (SAFETY_ARRAY_KEYS, safety_items),
    ]:
        for arr_key in keys:
            arr = data.get(arr_key)
            if not isinstance(arr, list):
                continue
            for item in arr:
                _add_mined_item(target_list, item)

    # Also mine features array for non-engine equipment
    features = data.get('features')
    if isinstance(features, list):
        for item in features:
            if isinstance(item, dict):
                item_type = str(item.get('type', '') or '').lower()
                if item_type not in ('inboard', 'outboard', 'engine', 'diesel', 'gasoline'):
                    _add_mined_item(equipment_items, item)

    if equipment_items and _is_empty(data.get('equipment')):
        data['equipment'] = equipment_items
    if electronics_items and _is_empty(data.get('electronics')):
        data['electronics'] = electronics_items
    if safety_items and _is_empty(data.get('safety_equipment')):
        data['safety_equipment'] = safety_items

    # ── d) Build description fallback from notes if missing ──
    if _is_empty(data.get('description')):
        notes = data.get('notes')
        if isinstance(notes, list):
            note_parts = []
            for note_item in notes:
                if isinstance(note_item, dict):
                    note_text = note_item.get('note') or note_item.get('text') or ''
                    cond_text = note_item.get('condition') or ''
                    parts = [str(p).strip() for p in [note_text, cond_text] if p]
                    if parts:
                        note_parts.append('. '.join(parts))
                elif isinstance(note_item, str) and note_item.strip():
                    note_parts.append(note_item.strip())
            if note_parts:
                data['description'] = ' '.join(note_parts)

    # ── e) Generate title from make/model/year if missing ──
    if _is_empty(data.get('title')):
        make = data.get('make', '') or ''
        model = data.get('model', '') or ''
        year = data.get('year')
        if make and model:
            parts = []
            if year:
                parts.append(str(year))
            parts.append(str(make).strip())
            parts.append(str(model).strip())
            data['title'] = ' '.join(parts)

    # ── f) Map Python→.NET field name aliases (copy, not rename) ──
    if _is_empty(data.get('broker_name')) and not _is_empty(data.get('seller_name')):
        data['broker_name'] = data['seller_name']
    if _is_empty(data.get('engine_horsepower')) and not _is_empty(data.get('total_power')):
        data['engine_horsepower'] = data['total_power']
    if _is_empty(data.get('length_overall')) and not _is_empty(data.get('length')):
        data['length_overall'] = data['length']

    return data


def _mine_text_for_accommodations(data: Dict[str, Any], text: str) -> None:
    """Extract cabin/berth/head counts from descriptive text."""
    text_lower = text.lower()

    if _is_empty(data.get('cabins')):
        m = re.search(r'(\d+)\s*(?:cabin|stateroom)s?', text_lower)
        if m:
            val = int(m.group(1))
            if 0 < val <= 50:
                data['cabins'] = val

    if _is_empty(data.get('berths')):
        m = re.search(r'(\d+)\s*(?:berth|sleep(?:ing)?(?:\s*place)?|bed)s?', text_lower)
        if m:
            val = int(m.group(1))
            if 0 < val <= 50:
                data['berths'] = val

    if _is_empty(data.get('heads')):
        m = re.search(r'(\d+)\s*(?:head|toilet|bathroom|wc)s?', text_lower)
        if m:
            val = int(m.group(1))
            if 0 < val <= 20:
                data['heads'] = val
