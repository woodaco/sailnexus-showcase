"""Reinforcement learning: reward signal computation, action-value
updates, policy improvement, and exploration/exploitation analysis.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import logging
import statistics
from collections import defaultdict
from datetime import datetime, timezone
from typing import Any, Dict

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import LearningEvent


class ReinforcementLearningMixin:
    """Reinforcement learning: reward signal computation, action-value"""

    async def _perform_reinforcement_learning(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Perform reinforcement learning based on rewards"""
        
        results = {}
        
        try:
            # Calculate reward signal
            reward = await self._calculate_reward_signal(learning_event)
            
            # Update action values
            action_updates = await self._update_action_values(
                learning_event.action_taken, reward, features
            )
            results['action_updates'] = action_updates
            
            # Policy improvement
            policy_updates = await self._improve_policy(reward, features)
            results['policy_updates'] = policy_updates
            
            # Exploration vs exploitation balance
            exploration_analysis = await self._analyze_exploration_exploitation(
                learning_event, reward
            )
            results['exploration'] = exploration_analysis
            
        except Exception as e:
            logger.debug(f"Reinforcement learning failed: {e}")
        
        return results
    
    # Feature extraction methods
    
    async def _calculate_reward_signal(self, learning_event: LearningEvent) -> float:
        """
        Calculate reward signal for reinforcement learning.

        Positive rewards for success, negative for failures.
        Magnitude based on performance metrics.
        """
        try:
            base_reward = 1.0 if learning_event.success else -0.5

            # Modify by performance quality
            if learning_event.performance_metrics:
                quality = learning_event.performance_metrics.get('quality_score', 0.5)
                speed = 1.0 - min(1.0, learning_event.performance_metrics.get('processing_time', 1.0) / 10.0)

                # Quality bonus/penalty
                base_reward += (quality - 0.5) * 0.5

                # Speed bonus
                base_reward += speed * 0.2

            return max(-1.0, min(1.0, base_reward))

        except Exception as e:
            logger.warning(f"Error calculating reward: {e}")
            return 0.0

    async def _update_action_values(
        self,
        action_taken: Dict[str, Any],
        reward: float,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """
        Update Q-values for state-action pairs.

        Uses temporal difference learning to update action values.
        """
        try:
            action_type = action_taken.get('type', 'default')

            # Initialize action value tracking if needed
            if 'action_values' not in self.__dict__:
                self.action_values = defaultdict(lambda: {'value': 0.0, 'count': 0})

            # Get current value
            current = self.action_values[action_type]

            # Temporal difference update
            alpha = self.learning_rate
            current['value'] = current['value'] + alpha * (reward - current['value'])
            current['count'] += 1

            # Check if this is a significant update
            significant_update = abs(reward - current['value']) > 0.2

            return {
                'action_type': action_type,
                'new_value': current['value'],
                'update_count': current['count'],
                'reward': reward,
                'significant_update': significant_update
            }

        except Exception as e:
            logger.warning(f"Error updating action values: {e}")
            return {'error': str(e)}

    async def _improve_policy(
        self,
        reward: float,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """
        Improve the action selection policy based on rewards.
        """
        try:
            # Track policy adjustments
            if 'policy_history' not in self.__dict__:
                self.policy_history = []

            # Simple epsilon-greedy policy adjustment
            # Decrease exploration if getting good rewards
            if reward > 0.5:
                new_epsilon = max(0.1, self.learning_rate * 0.95)
            else:
                new_epsilon = min(0.5, self.learning_rate * 1.05)

            policy_update = {
                'previous_learning_rate': self.learning_rate,
                'new_learning_rate': new_epsilon,
                'adjustment_reason': 'reward_based',
                'reward': reward,
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

            self.learning_rate = new_epsilon
            self.policy_history.append(policy_update)

            # Keep history manageable
            if len(self.policy_history) > 100:
                self.policy_history = self.policy_history[-100:]

            return policy_update

        except Exception as e:
            logger.warning(f"Error improving policy: {e}")
            return {'error': str(e)}

    async def _analyze_exploration_exploitation(
        self,
        learning_event: LearningEvent,
        reward: float
    ) -> Dict[str, Any]:
        """
        Analyze the exploration/exploitation balance.
        """
        try:
            # Track exploration vs exploitation
            if 'exploration_history' not in self.__dict__:
                self.exploration_history = {'explore': 0, 'exploit': 0, 'rewards': []}

            action = learning_event.action_taken
            is_exploration = action.get('exploration', False)

            if is_exploration:
                self.exploration_history['explore'] += 1
            else:
                self.exploration_history['exploit'] += 1

            self.exploration_history['rewards'].append(reward)

            # Calculate recent exploration rate
            total = self.exploration_history['explore'] + self.exploration_history['exploit']
            exploration_rate = self.exploration_history['explore'] / total if total > 0 else 0.5

            # Calculate average reward
            recent_rewards = self.exploration_history['rewards'][-100:]
            avg_reward = statistics.mean(recent_rewards) if recent_rewards else 0.0

            return {
                'exploration_rate': exploration_rate,
                'exploitation_rate': 1 - exploration_rate,
                'avg_reward': avg_reward,
                'total_episodes': total,
                'balance_recommendation': 'explore_more' if avg_reward < 0.3 else 'exploit_more' if exploration_rate > 0.3 else 'balanced'
            }

        except Exception as e:
            logger.warning(f"Error analyzing exploration/exploitation: {e}")
            return {'error': str(e)}

    # STRATEGY PREDICTION METHODS

