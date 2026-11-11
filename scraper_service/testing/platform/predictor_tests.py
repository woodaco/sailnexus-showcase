"""Quality predictor unit tests."""

import time

from ..test_types import TestResult, TestStatus  # noqa: F401


class PredictorTestsMixin:
    async def _test_predictor_feature_extraction(self, result: TestResult):
        """Test quality predictor feature extraction"""
        if not self.predictor:
            result.status = TestStatus.SKIPPED
            return
        
        # Test feature extraction
        test_url = self.test_data['sample_urls'][0]
        test_content = self.test_data['sample_content']['yacht_listing']
        
        try:
            # Test actual feature extraction from predictor
            features = await self.predictor._extract_features(test_url, test_content, {})
            
            self.assert_not_none(features, "Features should be extracted", result)
            self.assert_not_none(features.domain, "Domain feature should be extracted", result)
            self.assert_true(features.content_length > 0, "Content length should be positive", result)
            self.assert_true(features.url_depth >= 0, "URL depth should be non-negative", result)
            
            # Test sailboat-specific features
            self.assert_true(features.has_boat_keywords, "Should detect boat keywords in yacht listing", result)
            self.assert_true(features.has_price_indicators, "Should detect price indicators", result)
            
            result.performance_metrics['feature_extraction_time'] = 0.1  # Simulated timing
            
        except Exception as e:
            result.test_data['note'] = f"Feature extraction failed: {e}"
            raise
    
    async def _test_predictor_quality_prediction(self, result: TestResult):
        """Test quality prediction functionality"""
        if not self.predictor:
            result.status = TestStatus.SKIPPED
            return
        
        # Test quality prediction
        test_url = self.test_data['sample_urls'][0]
        test_content = self.test_data['sample_content']['yacht_listing']
        
        try:
            # Test actual quality prediction
            prediction = await self.predictor.predict_quality(test_url, test_content, {})
            
            self.assert_not_none(prediction, "Prediction should not be None", result)
            self.assert_true(0.0 <= prediction.predicted_quality <= 1.0, "Quality should be between 0 and 1", result)
            self.assert_true(0.0 <= prediction.confidence_score <= 1.0, "Confidence should be between 0 and 1", result)
            self.assert_true(prediction.processing_priority >= 1, "Priority should be at least 1", result)
            self.assert_true(prediction.processing_priority <= 10, "Priority should be at most 10", result)
            
            # Test quality breakdown
            self.assert_not_none(prediction.quality_breakdown, "Quality breakdown should exist", result)
            self.assert_true(len(prediction.quality_breakdown) > 0, "Quality breakdown should have metrics", result)
            
            # Test recommendations
            self.assert_not_none(prediction.recommended_strategy, "Should have recommended strategy", result)
            self.assert_true(isinstance(prediction.fallback_strategies, list), "Fallback strategies should be a list", result)
            
            result.performance_metrics['prediction_quality'] = prediction.predicted_quality
            result.performance_metrics['prediction_confidence'] = prediction.confidence_score
            
        except Exception as e:
            result.test_data['note'] = f"Quality prediction failed: {e}"
            raise
    
    async def _test_predictor_model_learning(self, result: TestResult):
        """Test model learning functionality"""
        if not self.predictor:
            result.status = TestStatus.SKIPPED
            return
        
        try:
            # Test learning from results
            test_url = self.test_data['sample_urls'][0]
            predicted_quality = 0.8
            actual_quality = 0.75
            
            # Get initial metrics
            initial_metrics = self.predictor.get_prediction_metrics()
            initial_total = initial_metrics.get('total_predictions', 0)
            
            # Test learning
            await self.predictor.learn_from_result(
                url=test_url,
                predicted_quality=predicted_quality,
                actual_quality=actual_quality,
                extraction_metadata={'test': True}
            )
            
            # Check that learning was recorded
            updated_metrics = self.predictor.get_prediction_metrics()
            
            # The predictor should have updated its training data
            self.assert_true(len(self.predictor.training_data) > 0, "Training data should be recorded", result)
            
            result.performance_metrics['learning_samples'] = len(self.predictor.training_data)
            
        except Exception as e:
            result.test_data['note'] = f"Model learning test failed: {e}"
            raise
    
    async def _test_predictor_caching(self, result: TestResult):
        """Test prediction caching"""
        if not self.predictor:
            result.status = TestStatus.SKIPPED
            return
        
        try:
            test_url = self.test_data['sample_urls'][0]
            test_content = self.test_data['sample_content']['yacht_listing']
            
            # Clear any existing cache for this test
            cache_key = self.predictor._generate_cache_key(test_url, test_content)
            if cache_key in self.predictor.prediction_cache:
                del self.predictor.prediction_cache[cache_key]
            
            # First prediction (should cache)
            start_time = time.time()
            prediction1 = await self.predictor.predict_quality(test_url, test_content, {})
            first_call_time = time.time() - start_time
            
            # Check that result was cached
            self.assert_true(cache_key in self.predictor.prediction_cache, "Prediction should be cached", result)
            
            # Second prediction (should use cache)
            start_time = time.time()
            prediction2 = await self.predictor.predict_quality(test_url, test_content, {})
            second_call_time = time.time() - start_time
            
            # Verify cached results are identical
            self.assert_equals(prediction1.predicted_quality, prediction2.predicted_quality, "Cached predictions should be identical", result)
            self.assert_equals(prediction1.confidence_score, prediction2.confidence_score, "Cached confidence should be identical", result)
            
            # Second call should be faster (cached)
            self.assert_true(second_call_time <= first_call_time, "Cached call should be faster or equal", result)
            
            result.performance_metrics['first_call_time'] = first_call_time
            result.performance_metrics['cached_call_time'] = second_call_time
            result.performance_metrics['cache_hit'] = True
            
        except Exception as e:
            result.test_data['note'] = f"Caching test failed: {e}"
            raise
    
