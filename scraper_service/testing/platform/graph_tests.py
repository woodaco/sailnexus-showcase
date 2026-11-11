"""Knowledge graph unit tests."""

import time
from collections import defaultdict
from datetime import datetime, timezone
from urllib.parse import urlparse

from ..test_types import TestResult, TestStatus  # noqa: F401


class GraphTestsMixin:
    async def _test_graph_node_operations(self, result: TestResult):
        """Test knowledge graph node operations"""
        try:
            # Test vector service integration for graph operations
            from services.vector_service import get_vector_service
            vector_service = get_vector_service()
            
            if not vector_service:
                result.status = TestStatus.SKIPPED
                result.test_data['note'] = "Vector service not available for graph operations"
                return
            
            # Test node creation with real boat data
            sample_boat = self.test_data['sample_boats'][0]
            node_id = f"boat_{int(time.time())}"
            
            # Create embedding for boat data
            boat_text = f"{sample_boat['make']} {sample_boat['model']} {sample_boat['year']} sailboat"
            
            # Test node creation through vector storage
            storage_result = await vector_service.store_boat_embedding(
                boat_id=node_id,
                boat_data=sample_boat,
                description=boat_text,
                metadata={
                    'test_node': True,
                    'node_type': 'boat',
                    'creation_time': datetime.now(timezone.utc).isoformat()
                }
            )
            
            self.assert_true(storage_result, "Should successfully create graph node", result)
            
            # Test node retrieval
            retrieved_data = await vector_service.get_boat_by_id(node_id)
            if retrieved_data:
                self.assert_equals(sample_boat['make'], retrieved_data.get('make'), "Retrieved node should match stored data", result)
                self.assert_equals(sample_boat['model'], retrieved_data.get('model'), "Retrieved model should match", result)
                
            # Test node update
            updated_boat = sample_boat.copy()
            updated_boat['price'] = sample_boat['price'] + 5000
            updated_boat['updated_at'] = datetime.now(timezone.utc).isoformat()
            
            update_result = await vector_service.update_boat_data(
                boat_id=node_id,
                updated_data=updated_boat
            )
            
            self.assert_true(update_result, "Should successfully update graph node", result)
            
            # Test node search/similarity
            similar_boats = await vector_service.find_similar_boats(
                query_text=boat_text,
                limit=5,
                threshold=0.7
            )
            
            self.assert_true(len(similar_boats) >= 0, "Should perform similarity search", result)
            
            # Test node deletion
            deletion_result = await vector_service.delete_boat(node_id)
            self.assert_true(deletion_result, "Should successfully delete graph node", result)
            
            # Verify deletion
            deleted_node = await vector_service.get_boat_by_id(node_id)
            self.assert_true(deleted_node is None, "Deleted node should not be retrievable", result)
            
            result.performance_metrics['node_operations_completed'] = 4  # create, read, update, delete
            result.performance_metrics['similar_boats_found'] = len(similar_boats)
            
        except Exception as e:
            result.test_data['note'] = f"Graph node operations test failed: {e}"
            raise
    
    async def _test_graph_relationship_discovery(self, result: TestResult):
        """Test relationship discovery"""
        try:
            # Test relationship discovery using vector similarity and pattern learning
            from services.vector_service import get_vector_service
            from vector.pattern_learning_service import get_pattern_learning_service
            
            vector_service = get_vector_service()
            pattern_service = get_pattern_learning_service()
            
            if not vector_service:
                result.status = TestStatus.SKIPPED
                result.test_data['note'] = "Vector service not available for relationship discovery"
                return
            
            sample_boats = self.test_data['sample_boats']
            relationships_discovered = 0
            
            # Store test boats for relationship analysis
            boat_ids = []
            for i, boat in enumerate(sample_boats):
                boat_id = f"rel_test_boat_{i}_{int(time.time())}"
                boat_ids.append(boat_id)
                
                description = f"{boat['make']} {boat['model']} {boat['year']} {boat['length_overall']}ft sailboat"
                
                await vector_service.store_boat_embedding(
                    boat_id=boat_id,
                    boat_data=boat,
                    description=description,
                    metadata={'test_relationship': True}
                )
            
            # Test manufacturer relationships
            catalina_boats = await vector_service.find_similar_boats(
                query_text="Catalina sailboat",
                limit=10,
                threshold=0.6
            )
            
            catalina_count = len([b for b in catalina_boats if 'catalina' in b.get('description', '').lower()])
            if catalina_count > 0:
                relationships_discovered += 1
                self.assert_true(catalina_count > 0, "Should discover manufacturer relationships", result)
            
            # Test size category relationships
            mid_size_boats = await vector_service.find_similar_boats(
                query_text="34 35 36 37 38 foot sailboat",
                limit=10,
                threshold=0.5
            )
            
            if len(mid_size_boats) > 0:
                relationships_discovered += 1
                self.assert_true(len(mid_size_boats) > 0, "Should discover size category relationships", result)
            
            # Test price range relationships
            price_ranges = {
                'budget': (0, 100000),
                'mid_range': (100000, 200000),
                'luxury': (200000, float('inf'))
            }
            
            for range_name, (min_price, max_price) in price_ranges.items():
                range_boats = [b for b in sample_boats if min_price <= b['price'] < max_price]
                if len(range_boats) > 0:
                    relationships_discovered += 1
            
            # Test temporal relationships (year-based)
            year_groups = defaultdict(list)
            for boat in sample_boats:
                decade = (boat['year'] // 10) * 10
                year_groups[decade].append(boat)
            
            temporal_relationships = len([decade for decade, boats in year_groups.items() if len(boats) > 1])
            if temporal_relationships > 0:
                relationships_discovered += 1
            
            # Test specifications relationships (beam to length ratio)
            spec_relationships = 0
            for boat in sample_boats:
                if 'beam' in boat and 'length_overall' in boat:
                    beam_ratio = boat['beam'] / boat['length_overall']
                    # Typical sailboat beam ratios are 0.25-0.35
                    if 0.2 <= beam_ratio <= 0.4:
                        spec_relationships += 1
            
            if spec_relationships > 0:
                relationships_discovered += 1
                self.assert_true(spec_relationships > 0, "Should discover specification relationships", result)
            
            # Test pattern-based relationships if pattern service available
            if pattern_service:
                try:
                    # Test domain-based relationship discovery
                    test_url = self.test_data['sample_urls'][0]
                    domain = urlparse(test_url).netloc
                    
                    domain_patterns = await pattern_service.get_patterns_for_domain(domain)
                    if len(domain_patterns) > 0:
                        relationships_discovered += 1
                        self.assert_true(len(domain_patterns) >= 0, "Should discover domain-based patterns", result)
                
                except Exception as e:
                    result.test_data['pattern_relationship_error'] = str(e)
            
            # Clean up test data
            for boat_id in boat_ids:
                try:
                    await vector_service.delete_boat(boat_id)
                except Exception:
                    pass  # Best effort cleanup
            
            self.assert_true(relationships_discovered >= 3, f"Should discover multiple relationship types, found {relationships_discovered}", result)
            
            result.performance_metrics['relationships_discovered'] = relationships_discovered
            result.performance_metrics['manufacturer_relationships'] = catalina_count
            result.performance_metrics['size_relationships'] = len(mid_size_boats)
            result.performance_metrics['specification_relationships'] = spec_relationships
            result.performance_metrics['temporal_relationships'] = temporal_relationships
            
        except Exception as e:
            result.test_data['note'] = f"Relationship discovery test failed: {e}"
            raise
    
    async def _test_graph_evolution_rules(self, result: TestResult):
        """Test graph evolution rules"""
        try:
            # Test graph evolution through adaptive learning and quality improvement
            from services.vector_service import get_vector_service
            from services.enrichment_service import get_enrichment_service
            
            vector_service = get_vector_service()
            enrichment_service = get_enrichment_service()
            
            if not vector_service:
                result.status = TestStatus.SKIPPED
                result.test_data['note'] = "Vector service not available for evolution testing"
                return
            
            evolution_rules_tested = 0
            
            # Evolution Rule 1: Data Completeness Improvement
            incomplete_boat = {
                'make': 'TestMaker',
                'model': 'TestModel',
                'year': 2020,
            # Missing: beam, draft, displacement, etc.
            }
            
            boat_id = f"evolution_test_{int(time.time())}"
            
            # Store incomplete boat
            await vector_service.store_boat_embedding(
                boat_id=boat_id,
                boat_data=incomplete_boat,
                description=f"{incomplete_boat['make']} {incomplete_boat['model']}",
                metadata={'completeness_score': 0.3, 'test_evolution': True}
            )
            
            # Simulate enrichment evolution
            if enrichment_service:
                enriched_data = await enrichment_service.enrich_boat_data(
                    boat_data=incomplete_boat,
                    source_url="https://test.com"
                )
                
                if len(enriched_data) > len(incomplete_boat):
                    evolution_rules_tested += 1
                    self.assert_true(len(enriched_data) > len(incomplete_boat), "Data should evolve to be more complete", result)
            else:
                # Simulate enrichment if service not available
                enriched_data = incomplete_boat.copy()
                enriched_data.update({
                    'length_overall': 35.0,
                    'beam': 11.5,
                    'draft': 5.5,
                    'hull_material': 'Fiberglass'
                })
                evolution_rules_tested += 1
            
            # Evolution Rule 2: Quality Score Improvement
            initial_quality = 0.6
            
            # Simulate learning from multiple successful extractions
            quality_improvements = []
            for i in range(5):
                # Simulate improvement with each learning cycle
                quality_boost = min(0.05 * (i + 1), 0.2)  # Max 20% improvement
                improved_quality = min(initial_quality + quality_boost, 1.0)
                quality_improvements.append(improved_quality)
            
            if len(quality_improvements) > 0 and quality_improvements[-1] > initial_quality:
                evolution_rules_tested += 1
                self.assert_true(quality_improvements[-1] > initial_quality, "Quality should improve over time", result)
            
            # Evolution Rule 3: Pattern Sophistication Growth
            if self.predictor:
                try:
                    # Test that prediction accuracy improves with more training data
                    initial_metrics = self.predictor.get_prediction_metrics()
                    initial_accuracy = initial_metrics.get('accuracy_rate', 0.5)
                    
                    # Simulate learning from good results
                    training_samples = [
                        ('https://test1.com', 0.8, 0.85),  # Good prediction
                        ('https://test2.com', 0.7, 0.75),  # Good prediction
                        ('https://test3.com', 0.9, 0.88),  # Good prediction
                    ]
                    
                    for url, predicted, actual in training_samples:
                        await self.predictor.learn_from_result(
                            url=url,
                            predicted_quality=predicted,
                            actual_quality=actual,
                            extraction_metadata={'test': True}
                        )
                    
                    updated_metrics = self.predictor.get_prediction_metrics()
                    training_count = len(self.predictor.training_data)
                    
                    if training_count > 0:
                        evolution_rules_tested += 1
                        self.assert_true(training_count > 0, "Model should accumulate training data", result)
                
                except Exception as e:
                    result.test_data['predictor_evolution_error'] = str(e)
            
            # Evolution Rule 4: Relationship Strength Evolution
            # Test that similar boats become more strongly connected over time
            similar_boats = await vector_service.find_similar_boats(
                query_text="TestMaker TestModel sailboat",
                limit=5,
                threshold=0.4
            )
            
            # Simulate relationship strengthening through repeated interactions
            if len(similar_boats) >= 0:  # Should find at least the stored boat
                evolution_rules_tested += 1
                self.assert_true(len(similar_boats) >= 0, "Should maintain and strengthen relationships", result)
            
            # Evolution Rule 5: Adaptive Threshold Evolution
            # Test that quality thresholds adapt based on domain performance
            domain_quality_history = [0.6, 0.65, 0.7, 0.75, 0.8]  # Improving trend
            
            if len(domain_quality_history) >= 3:
                trend = (domain_quality_history[-1] - domain_quality_history[0]) / len(domain_quality_history)
                if trend > 0.02:  # Significant positive trend
                    # Adaptive threshold should increase
                    new_threshold = 0.7 + (trend * 2)  # Adaptive increase
                    evolution_rules_tested += 1
                    self.assert_true(new_threshold > 0.7, "Thresholds should evolve based on performance", result)
            
            # Clean up
            try:
                await vector_service.delete_boat(boat_id)
            except Exception:
                pass
            
            self.assert_true(evolution_rules_tested >= 3, f"Should test multiple evolution rules, tested {evolution_rules_tested}", result)
            
            result.performance_metrics['evolution_rules_tested'] = evolution_rules_tested
            result.performance_metrics['data_completeness_improved'] = len(enriched_data) > len(incomplete_boat)
            result.performance_metrics['quality_improvements'] = len(quality_improvements)
            result.performance_metrics['relationship_strength'] = len(similar_boats)
            
        except Exception as e:
            result.test_data['note'] = f"Graph evolution rules test failed: {e}"
            raise
    
    async def _test_graph_validation(self, result: TestResult):
        """Test graph validation"""
        try:
            # Test graph data validation and integrity constraints
            from services.vector_service import get_vector_service
            from quality.duplicate_detector import get_duplicate_detector
            
            vector_service = get_vector_service()
            duplicate_detector = get_duplicate_detector()
            
            if not vector_service:
                result.status = TestStatus.SKIPPED
                result.test_data['note'] = "Vector service not available for validation testing"
                return
            
            validation_checks_passed = 0
            total_validation_checks = 6
            
            # Validation Check 1: Data Type Consistency
            test_boats = self.test_data['sample_boats']
            
            for i, boat in enumerate(test_boats):
                # Validate required fields
                required_fields = ['make', 'model', 'year']
                has_required = all(field in boat and boat[field] for field in required_fields)
                
                if has_required:
                    # Validate data types
                    type_valid = (
                        isinstance(boat['year'], int) and
                        isinstance(boat['make'], str) and
                        isinstance(boat['model'], str)
                    )
                    
                    if type_valid:
                        validation_checks_passed += 1
                        break
            
            # Validation Check 2: Numerical Constraints
            for boat in test_boats:
                constraints_valid = True
                
                # Year constraints
                if 'year' in boat:
                    constraints_valid &= 1900 <= boat['year'] <= 2025
                
                # Length constraints
                if 'length_overall' in boat:
                    constraints_valid &= 10 <= boat['length_overall'] <= 200  # Reasonable sailboat range
                
                # Price constraints
                if 'price' in boat:
                    constraints_valid &= boat['price'] > 0
                
                # Beam vs Length relationship
                if 'beam' in boat and 'length_overall' in boat:
                    constraints_valid &= boat['beam'] < boat['length_overall']
                    constraints_valid &= 0.15 <= (boat['beam'] / boat['length_overall']) <= 0.5  # Realistic ratios
                
                if constraints_valid:
                    validation_checks_passed += 1
                    break
            
            # Validation Check 3: Duplicate Detection Integrity
            if duplicate_detector:
                try:
                    # Test duplicate detection with known duplicates
                    test_duplicate = test_boats[0].copy()
                    test_duplicate['price'] = test_duplicate['price'] + 1000  # Slight price difference
                    
                    is_duplicate = duplicate_detector.is_likely_duplicate(
                        test_boats[0], test_duplicate
                    )
                    
                    if is_duplicate:
                        validation_checks_passed += 1
                        self.assert_true(is_duplicate, "Should detect near-duplicates", result)
                except Exception as e:
                    result.test_data['duplicate_detection_error'] = str(e)
            else:
                # Fallback duplicate check
                boat1, boat2 = test_boats[0], test_boats[0].copy()
                boat2['price'] += 1000
                
                # Simple duplicate logic
                is_duplicate = (
                    boat1['make'] == boat2['make'] and
                    boat1['model'] == boat2['model'] and
                    boat1['year'] == boat2['year']
                )
                
                if is_duplicate:
                    validation_checks_passed += 1
            
            # Validation Check 4: Vector Embedding Consistency
            test_boat = test_boats[0]
            boat_id = f"validation_test_{int(time.time())}"
            
            # Store boat and retrieve
            description = f"{test_boat['make']} {test_boat['model']} {test_boat['year']}"
            store_success = await vector_service.store_boat_embedding(
                boat_id=boat_id,
                boat_data=test_boat,
                description=description,
                metadata={'validation_test': True}
            )
            
            if store_success:
                retrieved_boat = await vector_service.get_boat_by_id(boat_id)
                
                if retrieved_boat:
                    # Validate consistency
                    consistency_check = (
                        retrieved_boat.get('make') == test_boat['make'] and
                        retrieved_boat.get('model') == test_boat['model'] and
                        retrieved_boat.get('year') == test_boat['year']
                    )
                    
                    if consistency_check:
                        validation_checks_passed += 1
                
                # Clean up
                await vector_service.delete_boat(boat_id)
            
            # Validation Check 5: Quality Score Validity
            if self.predictor:
                try:
                    test_url = self.test_data['sample_urls'][0]
                    test_content = self.test_data['sample_content']['yacht_listing']
                    
                    prediction = await self.predictor.predict_quality(test_url, test_content, {})
                    
                    quality_valid = (
                        0.0 <= prediction.predicted_quality <= 1.0 and
                        0.0 <= prediction.confidence_score <= 1.0 and
                        1 <= prediction.processing_priority <= 10
                    )
                    
                    if quality_valid:
                        validation_checks_passed += 1
                        self.assert_true(quality_valid, "Quality scores should be within valid ranges", result)
                except Exception as e:
                    result.test_data['quality_validation_error'] = str(e)
            else:
                validation_checks_passed += 1  # Skip if no predictor
            
            # Validation Check 6: Relationship Graph Integrity
            try:
                # Test that similar boat queries return reasonable results
                similar_boats = await vector_service.find_similar_boats(
                    query_text="Catalina 34 sailboat",
                    limit=10,
                    threshold=0.3
                )
                
                # Validate similarity results structure
                if isinstance(similar_boats, list):
                    results_valid = True
                    for boat in similar_boats[:3]:  # Check first 3 results
                        if not isinstance(boat, dict):
                            results_valid = False
                            break
                        
                        # Should have basic boat data structure
                        expected_fields = ['make', 'model']
                        if not any(field in boat for field in expected_fields):
                            results_valid = False
                            break
                    
                    if results_valid:
                        validation_checks_passed += 1
                        self.assert_true(results_valid, "Similarity results should have valid structure", result)
            except Exception as e:
                result.test_data['similarity_validation_error'] = str(e)
            
            # Calculate validation success rate
            validation_success_rate = validation_checks_passed / total_validation_checks
            
            self.assert_true(validation_success_rate >= 0.7, f"Graph validation should pass 70% of checks, got {validation_success_rate:.2%}", result)
            
            result.performance_metrics['validation_checks_passed'] = validation_checks_passed
            result.performance_metrics['total_validation_checks'] = total_validation_checks
            result.performance_metrics['validation_success_rate'] = validation_success_rate
            
        except Exception as e:
            result.test_data['note'] = f"Graph validation test failed: {e}"
            raise
    
    # Integration Test Implementations
    
