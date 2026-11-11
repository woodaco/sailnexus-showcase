"""Configuration value access (env → DB → defaults), env-detection, and
quality-threshold accessors for :class:`Config`.
"""

import logging
import os
from typing import Any, Dict

logger = logging.getLogger(__name__)


class AccessorsMixin:
    # Configuration access

    def get(self, key, default=None):
        """Get configuration value with priority: env var -> database -> defaults."""
        env_key = key.upper()

        try:
            value = os.getenv(env_key)
            if value is not None and value.strip() != '':
                if self._initialized:
                    cache_key = f"{env_key}:{default}"
                    self._config_cache[cache_key] = value
                return value
        except (ValueError, TypeError, AttributeError):
            pass

        if not self._initialized:
            return self.default_config.get(env_key, default)

        cache_key = f"{env_key}:{default}"
        if cache_key in self._config_cache:
            return self._config_cache[cache_key]

        try:
            if env_key in self._db_config:
                db_value = self._db_config[env_key]
                if db_value is not None and str(db_value).strip() != '':
                    self._config_cache[cache_key] = db_value
                    return db_value

            if env_key == 'LLM_BASE_URL':
                fallback_value = self.get('LLM_URL')
                self._config_cache[cache_key] = fallback_value
                return fallback_value

            fallback_value = self.default_config.get(env_key, default)
            self._config_cache[cache_key] = fallback_value
            return fallback_value

        except Exception as e:
            warning_msg = f"Failed to get configuration for {key}: {e}"
            self._warnings.append(warning_msg)
            return default

    def is_production(self) -> bool:
        try:
            env = self.get('ENVIRONMENT', 'development').lower()
            return env in ('production', 'prod')
        except (ValueError, TypeError, AttributeError):
            return False

    def is_development(self) -> bool:
        try:
            env = self.get('ENVIRONMENT', 'development').lower()
            return env in ('development', 'dev', 'local')
        except (ValueError, TypeError, AttributeError):
            return True

    def is_testing(self) -> bool:
        try:
            env = self.get('ENVIRONMENT', 'development').lower()
            return env in ('test', 'testing')
        except (ValueError, TypeError, AttributeError):
            return False

    def is_docker_environment(self) -> bool:
        try:
            if os.path.exists('/.dockerenv') or os.getenv('DOCKER_CONTAINER') == 'true':
                return True
            if os.path.exists('/proc/1/cgroup'):
                with open('/proc/1/cgroup') as f:
                    return 'docker' in f.read()
            return False
        except (OSError, IOError):
            return False

    def get_environment_info(self) -> Dict[str, Any]:
        try:
            return {
                'environment': self.get('ENVIRONMENT', 'unknown'),
                'is_production': self.is_production(),
                'is_development': self.is_development(),
                'is_testing': self.is_testing(),
                'is_docker': self.is_docker_environment(),
                'debug_mode': self.get_bool('DEBUG', False),
                'python_version': os.sys.version,
                'platform': os.sys.platform,
                'working_directory': os.getcwd(),
                'process_id': os.getpid(),
                'environment_variables': {
                    key: value for key, value in os.environ.items()
                    if key.startswith(('PYTHON_', 'LLM_', 'ASPNET_', 'REDIS_', 'QDRANT_', 'FLARESOLVERR_', 'DATABASE_'))
                    and not any(secret in key.lower() for secret in ['key', 'secret', 'password', 'token'])
                },
            }
        except Exception as e:
            return {'error': f'Failed to get environment info: {e}', 'environment': 'unknown'}

    def get_bool(self, key, default=False):
        value = self.get(key, str(default))
        return str(value).lower() in ('true', '1', 'yes', 'on')

    def get_int(self, key, default=0):
        try:
            return int(self.get(key, default))
        except (ValueError, TypeError):
            return default

    def get_float(self, key, default=0.0):
        try:
            return float(self.get(key, default))
        except (ValueError, TypeError):
            return default

    def get_quality_threshold(self, content_type: str = 'general') -> float:
        content_type_lower = content_type.lower()
        threshold_mapping = {
            'sailboat': 'SAILBOAT_QUALITY_THRESHOLD',
            'boat': 'BOAT_LISTING_THRESHOLD',
            'yacht': 'YACHT_LISTING_THRESHOLD',
            'general': 'GENERAL_QUALITY_THRESHOLD',
            'default': 'GENERAL_QUALITY_THRESHOLD',
        }
        if any(bt in content_type_lower for bt in ['boat', 'yacht', 'sail', 'marine', 'vessel']):
            config_key = threshold_mapping.get('sailboat', 'SAILBOAT_QUALITY_THRESHOLD')
        else:
            config_key = threshold_mapping.get(content_type_lower, 'GENERAL_QUALITY_THRESHOLD')
        return self.get_float(config_key, 70.0)

    def get_sailboat_threshold(self) -> float:
        return self.get_float('SAILBOAT_QUALITY_THRESHOLD', 50.0)

    def get_general_threshold(self) -> float:
        return self.get_float('GENERAL_QUALITY_THRESHOLD', 70.0)
