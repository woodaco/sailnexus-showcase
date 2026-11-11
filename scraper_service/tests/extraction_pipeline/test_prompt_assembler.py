"""Prompt assembler: placeholder substitution, missing content/url/field_list,
learned_rules array serialization, overhead count stability, unknown
placeholder passthrough, enum rendering via canonical values, schema_text
override.
"""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass, field
from typing import Optional
from unittest.mock import patch

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction_pipeline.prompt_assembler import (
    PromptAssembler,
    PromptAssemblyError,
)


@dataclass
class _FieldSchema:
    id: int
    field_name: str
    data_type: str = "string"
    required: bool = False
    aliases_json: Optional[str] = None
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    enum_mapping_group_id: Optional[int] = None
    description: Optional[str] = None
    display_order: int = 0


@dataclass
class _PromptTemplate:
    id: int
    name: str = "bl_v1"
    system_prompt: str = "System: {{url}} with {{field_list}}"
    user_prompt_template: str = "User: {{content}}\n\n{{schema_text}}\n\nRules:\n{{learned_rules}}"
    schema_text: str = ""
    is_active: bool = True
    measured_overhead_tokens: int = 0


@dataclass
class _Template:
    id: int
    key: str
    prompt_template_id: int
    field_schemas: list = field(default_factory=list)


@dataclass
class _EnumGroup:
    id: int
    name: str
    canonical_values_json: str


class _FakeExtraction:
    def __init__(self, prompts=None, enum_groups=None):
        self._prompts = {p.id: p for p in (prompts or [])}
        self._groups = {g.id: g for g in (enum_groups or [])}

    def get_prompt_template(self, pid):
        return self._prompts.get(pid)

    def get_enum_group(self, gid):
        return self._groups.get(gid)


class _FakeConfig:
    def __init__(self, extraction):
        self.extraction = extraction


def test_resolve_raises_when_prompt_template_missing():
    tpl = _Template(id=1, key="k", prompt_template_id=999, field_schemas=[])
    cfg = _FakeConfig(_FakeExtraction(prompts=[]))
    assembler = PromptAssembler()
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        with pytest.raises(PromptAssemblyError) as exc_info:
            assembler.build_messages(tpl, content="hi", url="u")
    assert "999" in str(exc_info.value)
    assert "k" in str(exc_info.value)


def test_resolve_raises_when_prompt_template_inactive():
    pt = _PromptTemplate(id=1, is_active=False)
    tpl = _Template(id=1, key="k", prompt_template_id=1)
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    assembler = PromptAssembler()
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        with pytest.raises(PromptAssemblyError) as exc_info:
            assembler.build_messages(tpl, content="hi", url="u")
    assert "inactive" in str(exc_info.value)


def test_build_field_list_empty_returns_sentinel():
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=[])
    assert PromptAssembler().build_field_list(tpl) == "(no fields defined)"


def test_build_field_list_marks_required_vs_optional():
    fields = [
        _FieldSchema(id=1, field_name="title", required=True, description="Full title"),
        _FieldSchema(id=2, field_name="notes", required=False, description="Optional"),
    ]
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=fields)
    out = PromptAssembler().build_field_list(tpl)
    assert "required" in out
    assert "optional" in out
    assert "title" in out
    assert "notes" in out


def test_build_field_list_enum_field_lists_canonical_values():
    cfg = _FakeConfig(_FakeExtraction(
        enum_groups=[_EnumGroup(id=7, name="hull_config", canonical_values_json='["Mono","Cat","Tri"]')]
    ))
    fields = [
        _FieldSchema(id=1, field_name="hull_configuration", data_type="string",
                     required=False, enum_mapping_group_id=7),
    ]
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=fields)
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        out = PromptAssembler().build_field_list(tpl)
    assert "Mono, Cat, Tri" in out
    assert "enum" in out


def test_build_field_list_sorts_by_display_order_then_name():
    fields = [
        _FieldSchema(id=1, field_name="zebra", display_order=10),
        _FieldSchema(id=2, field_name="alpha", display_order=0),
        _FieldSchema(id=3, field_name="beta", display_order=0),
    ]
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=fields)
    out = PromptAssembler().build_field_list(tpl)
    lines = out.splitlines()
    assert "alpha" in lines[0]
    assert "beta" in lines[1]
    assert "zebra" in lines[2]


def test_schema_text_uses_prompt_override_when_present():
    pt = _PromptTemplate(id=1, schema_text='{"custom": "override"}')
    tpl = _Template(id=1, key="k", prompt_template_id=1,
                    field_schemas=[_FieldSchema(id=1, field_name="title", required=True)])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        out = PromptAssembler().build_schema_text(tpl)
    assert out == '{"custom": "override"}'


def test_schema_text_auto_synthesizes_when_override_missing():
    pt = _PromptTemplate(id=1, schema_text="")
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=[
        _FieldSchema(id=1, field_name="title", data_type="string", required=True),
        _FieldSchema(id=2, field_name="price", data_type="float"),
        _FieldSchema(id=3, field_name="images", data_type="array"),
    ])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        out = PromptAssembler().build_schema_text(tpl)
    assert '"title": ""' in out
    assert '// required' in out
    assert '"price": 0.0' in out
    assert '"images": []' in out


def test_build_messages_substitutes_all_known_placeholders():
    pt = _PromptTemplate(id=1)
    tpl = _Template(id=1, key="k", prompt_template_id=1,
                    field_schemas=[_FieldSchema(id=1, field_name="title", required=True)])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        messages, overhead = PromptAssembler().build_messages(
            tpl, content="BODY", url="https://example/", learned_rules=[{"x": 1}],
        )
    assert messages[0]["role"] == "system"
    assert messages[1]["role"] == "user"
    assert "https://example/" in messages[0]["content"]
    assert "BODY" in messages[1]["content"]
    assert '"x":1' in messages[1]["content"]
    assert overhead >= 0


def test_unknown_placeholders_pass_through_verbatim():
    pt = _PromptTemplate(id=1, system_prompt="Keep {{future_feature}} literal",
                          user_prompt_template="{{content}}")
    tpl = _Template(id=1, key="k", prompt_template_id=1,
                    field_schemas=[_FieldSchema(id=1, field_name="t", required=True)])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        msgs, _ = PromptAssembler().build_messages(tpl, content="B", url="U")
    assert "{{future_feature}}" in msgs[0]["content"]


def test_empty_content_still_produces_valid_messages():
    pt = _PromptTemplate(id=1)
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=[])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        msgs, overhead = PromptAssembler().build_messages(tpl, content="", url="U")
    assert msgs[1]["role"] == "user"
    assert "{{content}}" not in msgs[1]["content"]


def test_none_learned_rules_renders_as_empty_string():
    pt = _PromptTemplate(id=1, system_prompt="S", user_prompt_template="{{learned_rules}}")
    tpl = _Template(id=1, key="k", prompt_template_id=1, field_schemas=[])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        msgs, _ = PromptAssembler().build_messages(tpl, content="B", url="U", learned_rules=None)
    assert msgs[1]["content"] == ""


def test_overhead_is_stable_across_rebuilds():
    pt = _PromptTemplate(id=1)
    tpl = _Template(id=1, key="k", prompt_template_id=1,
                    field_schemas=[_FieldSchema(id=1, field_name="title", required=True)])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    a = PromptAssembler()
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        m1 = a.measure_overhead(tpl)
        m2 = a.measure_overhead(tpl)
    assert m1 == m2


def test_overhead_is_independent_of_content_size():
    pt = _PromptTemplate(id=1)
    tpl = _Template(id=1, key="k", prompt_template_id=1,
                    field_schemas=[_FieldSchema(id=1, field_name="title", required=True)])
    cfg = _FakeConfig(_FakeExtraction(prompts=[pt]))
    a = PromptAssembler()
    with patch("extraction_pipeline.prompt_assembler.get_config", return_value=cfg):
        short_msgs, short_over = a.build_messages(tpl, content="x", url="U")
        long_msgs, long_over = a.build_messages(tpl, content="x" * 10000, url="U")
    assert len(long_msgs[1]["content"]) > len(short_msgs[1]["content"])
    assert short_over == long_over
