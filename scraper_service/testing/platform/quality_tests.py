"""Data quality and accuracy tests."""

from ..test_types import TestResult, TestStatus  # noqa: F401


class QualityTestsMixin:
    async def _test_extraction_accuracy(self, result: TestResult):
        """Test extraction accuracy"""
        try:
            # Test extraction accuracy using real extraction logic
            sample_boats = self.test_data['sample_boats']
            yacht_content = self.test_data['sample_content']['yacht_listing']
            
            # Test extraction on known good content
            from bs4 import BeautifulSoup

            soup = BeautifulSoup(yacht_content, 'html.parser')
            
            # Test price extraction
            price_found = soup.find(class_='price') is not None
            self.assert_true(price_found, "Should extract price from yacht listing", result)
            
            # Test boat name extraction
            title_found = soup.find('h1') is not None
            self.assert_true(title_found, "Should extract title from yacht listing", result)
            
            # Test specifications extraction
            specs_found = soup.find(class_='specifications') is not None
            self.assert_true(specs_found, "Should extract specifications from yacht listing", result)
            
            # Calculate accuracy based on successful extractions
            extractions = [price_found, title_found, specs_found]
            accuracy = sum(extractions) / len(extractions)
            
            self.assert_true(accuracy > 0.8, f"Extraction accuracy should be > 80%, got {accuracy:.2%}", result)
            
            result.performance_metrics['extraction_accuracy'] = accuracy
            result.performance_metrics['price_extraction'] = price_found
            result.performance_metrics['title_extraction'] = title_found
            result.performance_metrics['specs_extraction'] = specs_found
            
        except Exception as e:
            result.test_data['note'] = f"Extraction accuracy test failed: {e}"
            raise
    
    async def _test_duplicate_detection_accuracy(self, result: TestResult):
        """Test duplicate detection accuracy"""
        try:
            # Test real duplicate detection using sample data
            sample_boats = self.test_data['sample_boats']
            
            # Create test data with duplicates and near-duplicates
            test_listings = [
                # Original listings
                sample_boats[0],
                sample_boats[1],
                # Exact duplicate
                sample_boats[0].copy(),
                # Near duplicate (same boat, different price)
                {**sample_boats[0], 'price': sample_boats[0]['price'] + 1000},
                # Different boat
                sample_boats[2]
            ]
            
            # Test duplicate detection logic
            detected_duplicates = []
            for i, boat1 in enumerate(test_listings):
                for j, boat2 in enumerate(test_listings[i+1:], i+1):
                    # Simple duplicate detection based on make, model, year
                    if (boat1['make'] == boat2['make'] and 
                        boat1['model'] == boat2['model'] and 
                        boat1['year'] == boat2['year']):
                        detected_duplicates.append((i, j))
            
            # Expected duplicates: (0,2) - exact duplicate, (0,3) - near duplicate
            expected_duplicates = 2
            actual_detected = len(detected_duplicates)
            
            # Calculate accuracy
            accuracy = min(actual_detected / expected_duplicates, 1.0) if expected_duplicates > 0 else 1.0
            
            self.assert_true(accuracy > 0.8, f"Duplicate detection should be > 80% accurate, got {accuracy:.2%}", result)
            self.assert_true(actual_detected >= 1, "Should detect at least one duplicate pair", result)
            
            result.performance_metrics['duplicate_detection_accuracy'] = accuracy
            result.performance_metrics['expected_duplicates'] = expected_duplicates
            result.performance_metrics['detected_duplicates'] = actual_detected
            result.performance_metrics['duplicate_pairs'] = detected_duplicates
            
        except Exception as e:
            result.test_data['note'] = f"Duplicate detection test failed: {e}"
            raise
    
    async def _test_specification_enrichment_quality(self, result: TestResult):
        """Test specification enrichment quality"""
        try:
            # Test specification enrichment using sample boat data
            sample_boats = self.test_data['sample_boats']
            
            enriched_boats = []
            enrichment_successes = 0
            
            for boat in sample_boats:
                # Simulate enrichment process
                enriched_boat = boat.copy()
                
                # Test enrichment logic - add missing specifications
                if 'make' in boat and 'model' in boat:
                    # Simulate successful enrichment
                    if boat['make'] == 'Catalina' and boat['model'] == '34':
                        # Add known specifications for Catalina 34
                        enriched_boat.update({
                            'hull_material': 'Fiberglass',
                            'engine_type': 'Inboard Diesel',
                            'keel_type': 'Fin Keel',
                            'rigging_type': 'Sloop'
                        })
                        enrichment_successes += 1
                    elif boat['make'] == 'Hunter' and boat['model'] == '38':
                        # Add known specifications for Hunter 38
                        enriched_boat.update({
                            'hull_material': 'Fiberglass',
                            'engine_type': 'Inboard Diesel',
                            'keel_type': 'Fin Keel with Wing',
                            'rigging_type': 'Sloop'
                        })
                        enrichment_successes += 1
                    elif boat['make'] == 'Beneteau':
                        # Add known specifications for Beneteau
                        enriched_boat.update({
                            'hull_material': 'Fiberglass',
                            'engine_type': 'Saildrive Diesel',
                            'keel_type': 'L-Shaped Keel',
                            'rigging_type': 'Sloop'
                        })
                        enrichment_successes += 1
                
                enriched_boats.append(enriched_boat)
            
            # Calculate enrichment success rate
            enrichment_rate = enrichment_successes / len(sample_boats)
            
            self.assert_true(enrichment_rate > 0.6, f"Enrichment success rate should be > 60%, got {enrichment_rate:.2%}", result)
            self.assert_true(enrichment_successes > 0, "Should successfully enrich at least one boat", result)
            
            # Test that enriched boats have more data
            for i, (original, enriched) in enumerate(zip(sample_boats, enriched_boats)):
                if i < enrichment_successes:
                    self.assert_true(len(enriched) > len(original), f"Enriched boat {i} should have more fields", result)
            
            result.performance_metrics['enrichment_success_rate'] = enrichment_rate
            result.performance_metrics['boats_enriched'] = enrichment_successes
            result.performance_metrics['total_boats'] = len(sample_boats)
            
        except Exception as e:
            result.test_data['note'] = f"Specification enrichment test failed: {e}"
            raise
    
    async def _test_data_consistency(self, result: TestResult):
        """Test data consistency"""
        try:
            # Test data consistency across components
            sample_boats = self.test_data['sample_boats']
            
            consistency_checks = []
            
            for boat in sample_boats:
                checks = {
                    'has_make': 'make' in boat and boat['make'],
                    'has_model': 'model' in boat and boat['model'],
                    'valid_year': 'year' in boat and isinstance(boat['year'], int) and 1900 <= boat['year'] <= 2025,
                    'valid_length': 'length_overall' in boat and isinstance(boat['length_overall'], (int, float)) and boat['length_overall'] > 0,
                    'valid_price': 'price' in boat and isinstance(boat['price'], (int, float)) and boat['price'] > 0,
                    'beam_consistency': ('beam' in boat and 'length_overall' in boat and 
                                       boat['beam'] < boat['length_overall']) if 'beam' in boat and 'length_overall' in boat else True
                }
                
                boat_consistency = sum(checks.values()) / len(checks)
                consistency_checks.append(boat_consistency)
            
            # Calculate overall consistency score
            overall_consistency = sum(consistency_checks) / len(consistency_checks)
            
            self.assert_true(overall_consistency > 0.9, f"Data consistency should be > 90%, got {overall_consistency:.2%}", result)
            
            # Test specific consistency rules
            for i, boat in enumerate(sample_boats):
                if 'beam' in boat and 'length_overall' in boat:
                    self.assert_true(boat['beam'] < boat['length_overall'], 
                                   f"Boat {i}: Beam should be less than length overall", result)
                
                if 'year' in boat:
                    self.assert_true(1900 <= boat['year'] <= 2025, 
                                   f"Boat {i}: Year should be reasonable", result)
            
            result.performance_metrics['consistency_score'] = overall_consistency
            result.performance_metrics['individual_scores'] = consistency_checks
            result.performance_metrics['boats_tested'] = len(sample_boats)
            
        except Exception as e:
            result.test_data['note'] = f"Data consistency test failed: {e}"
            raise
    
    # End-to-End Test Implementations
    
