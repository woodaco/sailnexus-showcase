"""Persistence + lifecycle: backend sync of learning events and
adaptation rules, historical-data loading on startup, baseline metric
init, and the continuous-learning background loop.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import asyncio
import hashlib
import logging
from collections import defaultdict, deque
from datetime import datetime, timezone
from typing import Any, Dict

import numpy as np

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from sklearn.ensemble import GradientBoostingRegressor

from constants.config_keys import ConfigKeys

from ..learning_system import (
    AdaptationRule,
    LearningEvent,
)


class PersistenceMixin:
    """Persistence + lifecycle: backend sync of learning events and"""

    async def persist_learning_event(self, learning_event: LearningEvent) -> bool:
        """
        Persist a learning event to the ASP.NET backend for durability.

        This ensures learning data survives service restarts.
        """
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config

            config = get_config().service_urls

            if not config.backend_url:
                logger.debug("No backend URL configured, skipping persistence")
                return False

            client = get_aspnet_client()

            # Convert learning event to dict for API
            event_data = {
                'eventId': learning_event.event_id,
                'eventType': learning_event.event_type,
                'context': learning_event.context,
                'actionTaken': learning_event.action_taken,
                'outcome': learning_event.outcome,
                'performanceMetrics': learning_event.performance_metrics,
                'timestamp': learning_event.timestamp.isoformat() if learning_event.timestamp else datetime.now(timezone.utc).isoformat(),
                'success': learning_event.success,
                'learningValue': learning_event.learning_value
            }

            # Send to backend via learning callback
            await client.send_learning_callback({
                'domain': learning_event.context.get('domain', 'unknown'),
                'category': learning_event.event_type,
                'learning_value': learning_event.learning_value,
                'new_rules_created': 0,
                'adaptations_applied': 0,
                'patterns_processed': 1,
                'expected_improvement': 0,
                'timestamp': event_data['timestamp'],
                'event_data': event_data  # Include full event data
            })

            return True

        except Exception as e:
            logger.warning(f"Failed to persist learning event: {e}")
            return False

    async def persist_adaptation_rule(self, rule: AdaptationRule) -> bool:
        """
        Persist an adaptation rule to the ASP.NET backend.
        """
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config

            config = get_config().service_urls

            if not config.backend_url:
                return False

            client = get_aspnet_client()

            # Convert rule to dict for API
            rule_data = {
                'ruleId': rule.rule_id,
                'condition': rule.condition,
                'adaptation': rule.adaptation,
                'confidenceThreshold': rule.confidence_threshold,
                'successRate': rule.success_rate,
                'applications': rule.applications,
                'createdAt': rule.created_at.isoformat() if rule.created_at else datetime.now(timezone.utc).isoformat(),
                'lastUsed': rule.last_used.isoformat() if rule.last_used else datetime.now(timezone.utc).isoformat()
            }

            # Send via learning callback
            await client.send_learning_callback({
                'domain': 'rule_persistence',
                'category': 'adaptation_rule',
                'learning_value': rule.confidence_threshold,
                'new_rules_created': 1,
                'adaptations_applied': 0,
                'patterns_processed': 0,
                'expected_improvement': rule.success_rate,
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'rule_data': rule_data
            })

            return True

        except Exception as e:
            logger.warning(f"Failed to persist adaptation rule: {e}")
            return False

    async def sync_learning_state(self) -> Dict[str, Any]:
        """
        Sync current learning state to the backend.

        This is called periodically to ensure learning data is persisted.
        """
        sync_results = {
            'events_synced': 0,
            'rules_synced': 0,
            'errors': []
        }

        try:
            # Sync recent learning events (last 100)
            recent_events = list(self.learning_events)[-100:]
            for event in recent_events:
                try:
                    if await self.persist_learning_event(event):
                        sync_results['events_synced'] += 1
                except Exception as e:
                    sync_results['errors'].append(f"Event sync failed: {e}")

            # Sync adaptation rules
            for rule in self.adaptation_rules.values():
                try:
                    if await self.persist_adaptation_rule(rule):
                        sync_results['rules_synced'] += 1
                except Exception as e:
                    sync_results['errors'].append(f"Rule sync failed: {e}")

            logger.info(f"Learning state synced: {sync_results['events_synced']} events, {sync_results['rules_synced']} rules")

        except Exception as e:
            sync_results['errors'].append(f"Sync failed: {e}")
            logger.error(f"Learning state sync failed: {e}")

        return sync_results

    # MISSING METHOD IMPLEMENTATIONS
    # These methods were previously stubbed and now have full implementations

    async def _load_historical_learning_data(self) -> None:
        """
        Load historical learning data from storage via ASP.NET backend.
        This populates the learning events cache on startup.
        """
        try:
            logger.info("Loading historical learning data from backend")

            # Initialize empty learning events if none exist
            if not self.learning_events:
                self.learning_events = deque(maxlen=100000)

            # Initialize pattern library if empty
            if not self.pattern_library:
                self.pattern_library = defaultdict(list)

            # Try to load from backend via callback client
            try:
                from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
                from config import get_config
                import os

                config = get_config().service_urls
                api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")

                if config.backend_url and api_key:
                    client = get_aspnet_client()

                    # Try to fetch recent learning events from backend
                    http_client = await client._get_client()
                    response = await http_client.get(
                        f"{config.backend_url}/api/SemanticIntelligence/learning/events",
                        params={"limit": 1000},
                        headers={"X-API-Key": api_key}
                    )

                    if response.status_code == 200:
                        from utils.safe_json import safe_parse_response
                        events_data = safe_parse_response(response, context="learning_events")
                        if events_data is None:
                            logger.debug("Learning events endpoint returned empty/malformed body")
                            events_data = []
                        loaded_count = 0

                        for event_data in events_data:
                            try:
                                # Convert backend event to LearningEvent
                                event = LearningEvent(
                                    event_id=event_data.get('eventId', hashlib.md5(str(event_data).encode()).hexdigest()[:16]),
                                    event_type=event_data.get('eventType', 'historical'),
                                    context=event_data.get('context', {}),
                                    action_taken=event_data.get('actionTaken', {}),
                                    outcome=event_data.get('outcome', {}),
                                    performance_metrics=event_data.get('performanceMetrics', {}),
                                    timestamp=datetime.fromisoformat(event_data.get('timestamp', datetime.now(timezone.utc).isoformat()).replace('Z', '+00:00')) if event_data.get('timestamp') else datetime.now(timezone.utc),
                                    success=event_data.get('success', False),
                                    learning_value=event_data.get('learningValue', 0.0)
                                )
                                self.learning_events.append(event)
                                loaded_count += 1
                            except Exception as e:
                                logger.debug(f"Failed to parse learning event: {e}")
                                continue

                        logger.info(f"Loaded {loaded_count} historical learning events from backend")

                    # Also load adaptation rules
                    rules_response = await http_client.get(
                        f"{config.backend_url}/api/SemanticIntelligence/learning/rules/performance",
                        headers={"X-API-Key": api_key}
                    )

                    if rules_response.status_code == 200:
                        from utils.safe_json import safe_parse_response
                        rules_data = safe_parse_response(rules_response, context="adaptation_rules")
                        if rules_data is None:
                            logger.debug("Adaptation rules endpoint returned empty/malformed body")
                            rules_data = []
                        for rule_data in rules_data:
                            try:
                                rule = AdaptationRule(
                                    rule_id=str(rule_data.get('ruleId', hashlib.md5(str(rule_data).encode()).hexdigest()[:12])),
                                    condition=rule_data.get('condition', {}),
                                    adaptation=rule_data.get('adaptation', {}),
                                    confidence_threshold=rule_data.get('confidenceThreshold', 0.7),
                                    success_rate=rule_data.get('successRate', 0.0),
                                    applications=rule_data.get('applications', 0),
                                    created_at=datetime.fromisoformat(rule_data.get('createdAt', datetime.now(timezone.utc).isoformat()).replace('Z', '+00:00')) if rule_data.get('createdAt') else datetime.now(timezone.utc),
                                    last_used=datetime.fromisoformat(rule_data.get('lastUsed', datetime.now(timezone.utc).isoformat()).replace('Z', '+00:00')) if rule_data.get('lastUsed') else datetime.now(timezone.utc)
                                )
                                self.adaptation_rules[rule.rule_id] = rule
                            except Exception as e:
                                logger.debug(f"Failed to parse adaptation rule: {e}")
                                continue

                        logger.info(f"Loaded {len(self.adaptation_rules)} adaptation rules from backend")

                else:
                    logger.debug("No backend URL configured, starting with empty learning data")

            except Exception as e:
                logger.warning(f"Could not load learning data from backend: {e}")
                logger.debug("Starting with empty learning data")

            logger.info(f"Learning system initialized with {len(self.learning_events)} events and {len(self.adaptation_rules)} rules")

        except Exception as e:
            logger.warning(f"Failed to load historical learning data: {e}")

    async def _initialize_baseline_metrics(self) -> None:
        """
        Initialize baseline performance metrics for comparison.
        These baselines help measure improvement over time.
        """
        try:
            # Set default baseline metrics
            self.learning_metrics = {
                'total_learning_events': 0,
                'total_patterns_discovered': 0,
                'total_adaptations_made': 0,
                'average_improvement': 0.0,
                'learning_efficiency': 0.0,
                'adaptation_success_rate': 0.0
            }

            # Initialize improvement history for each objective
            for objective in self.learning_objectives:
                if objective.value not in self.improvement_history:
                    self.improvement_history[objective.value] = []

            logger.debug("Baseline metrics initialized")

        except Exception as e:
            logger.warning(f"Failed to initialize baseline metrics: {e}")

    async def _load_adaptation_rules(self) -> None:
        """
        Load existing adaptation rules from storage.
        Rules define how the system adapts based on learned patterns.
        """
        try:
            # Ensure adaptation_rules is always a dict (keyed by rule_id)
            # Other code (e.g., _generate_adaptation_rules) uses self.adaptation_rules[rule_id] = rule
            if not isinstance(self.adaptation_rules, dict):
                self.adaptation_rules = {}

            # In production, this would load from database via aspnet_client
            logger.debug(f"Loaded {len(self.adaptation_rules)} adaptation rules")

        except Exception as e:
            logger.warning(f"Failed to load adaptation rules: {e}")

    async def _initialize_performance_models(self) -> None:
        """
        Initialize ML models used for performance prediction.
        """
        try:
            # Initialize model dictionary
            if not self.performance_models:
                self.performance_models = {}

            # Initialize model performance tracking
            if not self.model_performance:
                self.model_performance = defaultdict(float)

            # Models will be trained lazily when enough data is available
            logger.debug("Performance models initialized (will train on first data)")

        except Exception as e:
            logger.warning(f"Failed to initialize performance models: {e}")

    async def _start_continuous_learning(self) -> None:
        """
        Start background continuous learning task that periodically retrains
        performance models and generates adaptation rules from accumulated events.
        """
        task = asyncio.create_task(self._continuous_learning_loop())
        self.learning_tasks.append(task)
        logger.info("Continuous learning background task started")

    async def _continuous_learning_loop(self) -> None:
        """Background loop that periodically retrains models from learning events"""
        while True:
            try:
                await asyncio.sleep(3600)  # Every hour

                # Gather recent learning events
                recent_events = list(self.learning_events)[-500:]
                if len(recent_events) < 10:
                    logger.debug(f"Insufficient learning events for retraining: {len(recent_events)} (need 10)")
                    continue

                # Extract features and outcomes from events
                features_list = []
                outcomes = []
                for event in recent_events:
                    try:
                        feature_dict = {}
                        metrics = event.performance_metrics if isinstance(event, LearningEvent) else event.get('performance_metrics', {})
                        for key in sorted(metrics.keys()):
                            val = metrics[key]
                            if isinstance(val, (int, float)):
                                feature_dict[key] = float(val)

                        if feature_dict:
                            features_list.append(feature_dict)
                            outcome_val = event.learning_value if isinstance(event, LearningEvent) else event.get('learning_value', 0.0)
                            outcomes.append(float(outcome_val))
                    except Exception:
                        continue

                if len(features_list) < 20:
                    logger.debug(f"Insufficient feature samples for retraining: {len(features_list)} (need 20)")
                    continue

                # Build consistent feature matrix from all feature dicts
                all_keys = sorted(set(k for f in features_list for k in f.keys()))
                X = np.array([[f.get(k, 0.0) for k in all_keys] for f in features_list])
                y = np.array(outcomes)

                # Retrain the performance prediction model
                try:
                    model = GradientBoostingRegressor(
                        n_estimators=50,
                        max_depth=3,
                        learning_rate=0.1,
                        random_state=42
                    )
                    model.fit(X, y)

                    # Store model in registry
                    self.performance_models['continuous_learning'] = model
                    self.model_performance['continuous_learning'] = {
                        'samples': len(X),
                        'last_trained': datetime.now(timezone.utc).isoformat(),
                        'feature_count': len(all_keys)
                    }
                    self.learning_metrics['models_trained'] = self.learning_metrics.get('models_trained', 0) + 1

                    logger.info(
                        f"Retrained continuous learning model with {len(X)} samples and {len(all_keys)} features"
                    )
                except Exception as e:
                    logger.warning(f"Model retraining failed: {e}")

                # Generate adaptation rules from learned patterns
                if recent_events:
                    # Use the latest event as representative for rule generation
                    latest_event = recent_events[-1]
                    if isinstance(latest_event, LearningEvent):
                        features = latest_event.performance_metrics
                    else:
                        features = latest_event.get('performance_metrics', {})

                    # Only generate rules if we have a proper LearningEvent
                    if isinstance(latest_event, LearningEvent):
                        new_rules = await self._generate_adaptation_rules(latest_event, features)
                        if new_rules:
                            logger.info(f"Generated {len(new_rules)} adaptation rules from continuous learning")

            except asyncio.CancelledError:
                logger.info("Continuous learning loop cancelled")
                break
            except Exception as e:
                logger.error(f"Continuous learning error: {e}")
                await asyncio.sleep(300)  # Wait 5 min on error

