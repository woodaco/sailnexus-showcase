"""Sub-package splitting ``CallbackPublisher`` into focused mixins.

Each leaf is a mixin that operates on the ``self._publisher`` attribute
established by ``CallbackPublisher.__init__``. Composed into the public
class via multiple inheritance so existing call sites
(``integrations.callback_publisher.CallbackPublisher``,
``integrations.callback_publisher.get_callback_publisher``,
``integrations.callback_publisher._decode_entities``) need no changes.

Leaves:
- ``_helpers`` — module-level helpers (``_coerce_run_id``,
  ``_decode_entities``, ``_model_dump``).
- ``run_lifecycle`` — scraping started / completed / failed / stopped.
- ``progress`` — progress + detailed progress publishers.
- ``listings_captures`` — listings, discovery, pipeline + DOM captures.
- ``worker_errors`` — heartbeat, worker failed, listings error.
- ``semantic_results`` — batch semantic / market / recommendation /
  learning callback results.
- ``broadcasts`` — single-event broadcasts (analysis progress / complete,
  market update, recommendation generated, learning event, quality
  prediction, send_learning_callback, adaptive learning update).
- ``fixtures`` — fixture pipeline + seed item callbacks.
"""

from ._helpers import _coerce_run_id, _decode_entities, _model_dump
from .run_lifecycle import RunLifecycleMixin
from .progress import ProgressMixin
from .listings_captures import ListingsCapturesMixin
from .worker_errors import WorkerErrorsMixin
from .semantic_results import SemanticResultsMixin
from .broadcasts import BroadcastsMixin
from .fixtures import FixturesMixin

from streams.redis_stream_publisher import RedisStreamPublisher


class CallbackPublisher(
    RunLifecycleMixin,
    ProgressMixin,
    ListingsCapturesMixin,
    WorkerErrorsMixin,
    SemanticResultsMixin,
    BroadcastsMixin,
    FixturesMixin,
):
    """Typed, stream-only callback surface for the scraper → backend contract.

    All methods are best-effort: they catch and log exceptions so a
    Redis outage never propagates into the extraction pipeline. Each
    method returns the stream entry ID (``Optional[str]``) on success
    or ``None`` on failure.
    """

    def __init__(self, redis_stream_publisher: RedisStreamPublisher) -> None:
        self._publisher = redis_stream_publisher


__all__ = [
    "CallbackPublisher",
    "RunLifecycleMixin",
    "ProgressMixin",
    "ListingsCapturesMixin",
    "WorkerErrorsMixin",
    "SemanticResultsMixin",
    "BroadcastsMixin",
    "FixturesMixin",
    "_coerce_run_id",
    "_decode_entities",
    "_model_dump",
]
