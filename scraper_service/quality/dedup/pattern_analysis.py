"""
Advanced similarity-pattern analysis for `DuplicateDetector`.

Statistical + ML-flavoured pattern detection: feature extraction
(text / numerical / categorical), similarity matrices (weighted
Euclidean / Jaccard / cosine / boat-specific), clustering
(price / size / age / make-model / geography / features), anomaly
detection (price / specification / content / source), and
recommendation synthesis. Composed into `DuplicateDetector` via
multiple inheritance.

NOTE: this mixin re-defines `_calculate_boat_specific_similarity` taking
a `List[Dict[str, Any]]` (records → similarity matrix). The
`CrossSourceMixin` defines the same name as a pair-wise scorer. Listing
this mixin BEFORE `CrossSourceMixin` in the bases tuple preserves the
historic behaviour where the matrix-form definition shadows the
pair-form (it was the second `def` in the original module).
"""

import logging
import statistics
from datetime import datetime
from typing import Any, Dict, List, Tuple

from utils.data_utils import extract_numeric_value, text_similarity, extract_domain

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


class PatternAnalysisMixin:
    async def detect_similarity_patterns(
        self,
        records: List[Dict[str, Any]],
        use_ml_features: bool = True
    ) -> Dict[str, Any]:
        """Detect similarity patterns using ML and statistical analysis"""

        import time
        start_time = time.time()

        try:
            logger.info(f"Analyzing similarity patterns for {len(records)} records")

            # Initialize pattern analysis results
            pattern_analysis = {
                'similarity_clusters': [],
                'anomaly_groups': [],
                'statistical_patterns': {},
                'ml_insights': {},
                'recommendation_patterns': [],
                'processing_time_ms': 0
            }

            if len(records) < 2:
                return pattern_analysis

            # 1. Statistical similarity analysis
            statistical_patterns = await self._analyze_statistical_similarity_patterns(records)
            pattern_analysis['statistical_patterns'] = statistical_patterns

            # 2. ML-based feature clustering
            if use_ml_features:
                ml_insights = await self._analyze_ml_similarity_features(records)
                pattern_analysis['ml_insights'] = ml_insights

            # 3. Advanced clustering using multiple algorithms
            similarity_clusters = await self._perform_clustering(records)
            pattern_analysis['similarity_clusters'] = similarity_clusters

            # 4. Anomaly detection for unusual patterns
            anomaly_groups = await self._detect_similarity_anomalies(records)
            pattern_analysis['anomaly_groups'] = anomaly_groups

            # 5. Generate pattern-based recommendations
            recommendation_patterns = await self._generate_pattern_recommendations(
                statistical_patterns, ml_insights, similarity_clusters, anomaly_groups
            )
            pattern_analysis['recommendation_patterns'] = recommendation_patterns

            processing_time = (time.time() - start_time) * 1000
            pattern_analysis['processing_time_ms'] = processing_time

            logger.info(f"Advanced similarity pattern analysis completed in {processing_time:.1f}ms")

            return pattern_analysis

        except Exception as e:
            logger.error(f"Advanced similarity pattern analysis failed: {e}")
            return {
                'similarity_clusters': [],
                'anomaly_groups': [],
                'statistical_patterns': {},
                'ml_insights': {},
                'recommendation_patterns': [],
                'processing_time_ms': (time.time() - start_time) * 1000,
                'error': str(e)
            }

    async def _analyze_statistical_similarity_patterns(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze statistical patterns in similarity"""
        patterns = {}

        try:
            # Price distribution analysis
            prices = []
            for record in records:
                price = extract_numeric_value(record.get('price'))
                if price:
                    prices.append(price)

            if prices:
                patterns['price_distribution'] = {
                    'mean': statistics.mean(prices),
                    'median': statistics.median(prices),
                    'std_dev': statistics.stdev(prices) if len(prices) > 1 else 0,
                    'outliers': self._detect_price_outliers(prices),
                    'clusters': self._cluster_prices(prices)
                }

            # Year distribution analysis
            years = []
            for record in records:
                year = extract_numeric_value(record.get('year'))
                if year:
                    years.append(year)

            if years:
                patterns['year_distribution'] = {
                    'mean': statistics.mean(years),
                    'median': statistics.median(years),
                    'range': (min(years), max(years)),
                    'decade_clusters': self._cluster_by_decade(years)
                }

            # Length distribution analysis
            lengths = []
            for record in records:
                length = extract_numeric_value(record.get('length'))
                if length:
                    lengths.append(length)

            if lengths:
                patterns['length_distribution'] = {
                    'mean': statistics.mean(lengths),
                    'median': statistics.median(lengths),
                    'size_categories': self._categorize_boat_sizes(lengths)
                }

            # Make/model frequency analysis
            makes = [record.get('make', '').lower() for record in records if record.get('make')]
            models = [record.get('model', '').lower() for record in records if record.get('model')]

            if makes:
                make_frequency = {}
                for make in makes:
                    make_frequency[make] = make_frequency.get(make, 0) + 1
                patterns['make_frequency'] = dict(sorted(make_frequency.items(), key=lambda x: x[1], reverse=True)[:10])

            if models:
                model_frequency = {}
                for model in models:
                    model_frequency[model] = model_frequency.get(model, 0) + 1
                patterns['model_frequency'] = dict(sorted(model_frequency.items(), key=lambda x: x[1], reverse=True)[:10])

            # Location clustering
            locations = [record.get('location', '') for record in records if record.get('location')]
            if locations:
                patterns['location_clusters'] = self._cluster_locations(locations)

            return patterns

        except Exception as e:
            logger.error(f"Statistical pattern analysis failed: {e}")
            return {}

    async def _analyze_ml_similarity_features(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze similarity using ML-based features"""
        ml_insights = {}

        try:
            # Text similarity analysis using TF-IDF-like approach
            text_features = await self._extract_text_similarity_features(records)
            ml_insights['text_similarity'] = text_features

            # Numerical feature correlation analysis
            numerical_features = await self._extract_numerical_similarity_features(records)
            ml_insights['numerical_correlation'] = numerical_features

            # Categorical feature analysis
            categorical_features = await self._extract_categorical_similarity_features(records)
            ml_insights['categorical_patterns'] = categorical_features

            # Composite similarity scoring
            composite_scores = await self._calculate_composite_similarity_scores(records)
            ml_insights['composite_scores'] = composite_scores

            return ml_insights

        except Exception as e:
            logger.error(f"ML similarity feature analysis failed: {e}")
            return {}

    async def _extract_text_similarity_features(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Extract text similarity features using advanced NLP techniques"""
        features = {}

        try:
            # Collect all text content
            text_corpus = []
            for record in records:
                text_content = []
                for field in ['title', 'description', 'make', 'model']:
                    value = record.get(field, '')
                    if value:
                        text_content.append(str(value))
                text_corpus.append(' '.join(text_content))

            if not text_corpus:
                return features

            # Simple TF-IDF-like analysis. Only document-frequency is needed
            # for the significance metric below; per-document word counts are
            # not consulted, so we don't compute a separate term-frequency
            # table.
            document_frequency = {}

            for doc in text_corpus:
                words = set(doc.lower().split())
                for word in words:
                    if len(word) > 3:  # Filter short words
                        document_frequency[word] = document_frequency.get(word, 0) + 1

            # Calculate significant terms
            num_docs = len(text_corpus)
            significant_terms = []

            for word, doc_freq in document_frequency.items():
                # Words that appear in 2-50% of documents are potentially significant
                if 2 <= doc_freq <= num_docs * 0.5:
                    significance = doc_freq / num_docs
                    significant_terms.append((word, significance, doc_freq))

            # Sort by significance
            significant_terms.sort(key=lambda x: x[1], reverse=True)

            features['significant_terms'] = significant_terms[:20]  # Top 20 terms

            # Calculate text similarity matrix (simplified)
            similarity_matrix = []
            for i, text1 in enumerate(text_corpus):
                row = []
                for j, text2 in enumerate(text_corpus):
                    if i == j:
                        similarity = 1.0
                    else:
                        similarity = text_similarity(text1, text2)
                    row.append(similarity)
                similarity_matrix.append(row)

            features['similarity_matrix'] = similarity_matrix

            # Identify highly similar text clusters
            similar_pairs = []
            for i in range(len(similarity_matrix)):
                for j in range(i + 1, len(similarity_matrix)):
                    if similarity_matrix[i][j] > 0.7:  # High similarity threshold
                        similar_pairs.append((i, j, similarity_matrix[i][j]))

            features['similar_text_pairs'] = similar_pairs

            return features

        except Exception as e:
            logger.error(f"Text similarity feature extraction failed: {e}")
            return {}

    async def _extract_numerical_similarity_features(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Extract numerical similarity features and correlations"""
        features = {}

        try:
            # Extract numerical data
            numerical_data = {
                'price': [],
                'year': [],
                'length': [],
                'beam': [],
                'draft': []
            }

            for record in records:
                for field in numerical_data.keys():
                    value = extract_numeric_value(record.get(field))
                    numerical_data[field].append(value if value is not None else 0)

            # Calculate correlations between numerical features
            correlations = {}
            field_pairs = [
                ('price', 'length'), ('price', 'year'), ('length', 'beam'),
                ('length', 'draft'), ('year', 'price')
            ]

            for field1, field2 in field_pairs:
                data1 = [x for x in numerical_data[field1] if x > 0]
                data2 = [numerical_data[field2][i] for i, x in enumerate(numerical_data[field1]) if x > 0]

                if len(data1) > 1 and len(data2) > 1:
                    correlation = self._calculate_correlation(data1, data2)
                    correlations[f"{field1}_{field2}"] = correlation

            features['correlations'] = correlations

            # Identify numerical outliers
            outliers = {}
            for field, values in numerical_data.items():
                valid_values = [x for x in values if x > 0]
                if len(valid_values) > 2:
                    outliers[field] = self._identify_statistical_outliers(valid_values)

            features['outliers'] = outliers

            # Calculate numerical similarity clusters
            similarity_clusters = await self._cluster_by_numerical_similarity(records, numerical_data)
            features['numerical_clusters'] = similarity_clusters

            return features

        except Exception as e:
            logger.error(f"Numerical similarity feature extraction failed: {e}")
            return {}

    async def _extract_categorical_similarity_features(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Extract categorical similarity patterns"""
        features = {}

        try:
            categorical_fields = ['make', 'model', 'condition', 'hull_material', 'fuel_type', 'boat_type']

            for field in categorical_fields:
                values = [record.get(field, '').lower().strip() for record in records if record.get(field)]

                if values:
                    # Value frequency
                    frequency = {}
                    for value in values:
                        frequency[value] = frequency.get(value, 0) + 1

                    # Most common values
                    sorted_freq = sorted(frequency.items(), key=lambda x: x[1], reverse=True)
                    features[f"{field}_frequency"] = sorted_freq[:10]

                    # Diversity measure
                    unique_values = len(set(values))
                    total_values = len(values)
                    diversity = unique_values / total_values if total_values > 0 else 0
                    features[f"{field}_diversity"] = diversity

                    # Similarity groups
                    similarity_groups = self._group_similar_categorical_values(values)
                    features[f"{field}_similarity_groups"] = similarity_groups

            return features

        except Exception as e:
            logger.error(f"Categorical similarity feature extraction failed: {e}")
            return {}

    async def _calculate_composite_similarity_scores(self, records: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Calculate composite similarity scores using multiple algorithms"""
        scores = {}

        try:
            # Initialize similarity methods
            similarity_methods = {
                'weighted_euclidean': await self._calculate_weighted_euclidean_similarity(records),
                'jaccard_similarity': await self._calculate_jaccard_similarity(records),
                'cosine_similarity': await self._calculate_cosine_similarity(records),
                'boat_specific_similarity': await self._calculate_boat_specific_similarity(records)
            }

            scores['method_scores'] = similarity_methods

            # Calculate ensemble similarity score
            ensemble_scores = []
            for i in range(len(records)):
                for j in range(i + 1, len(records)):
                    method_scores = []
                    for method, similarities in similarity_methods.items():
                        if i < len(similarities) and j < len(similarities[i]):
                            method_scores.append(similarities[i][j])

                    if method_scores:
                        ensemble_score = statistics.mean(method_scores)
                        ensemble_scores.append((i, j, ensemble_score))

            # Sort by similarity score
            ensemble_scores.sort(key=lambda x: x[2], reverse=True)
            scores['ensemble_similarities'] = ensemble_scores[:50]  # Top 50 most similar pairs

            return scores

        except Exception as e:
            logger.error(f"Composite similarity score calculation failed: {e}")
            return {}

    async def _perform_clustering(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Perform clustering using multiple algorithms"""
        clusters = []

        try:
            # 1. Price-based clustering
            price_clusters = await self._cluster_by_price_ranges(records)
            clusters.extend(price_clusters)

            # 2. Size-based clustering
            size_clusters = await self._cluster_by_boat_size(records)
            clusters.extend(size_clusters)

            # 3. Age-based clustering
            age_clusters = await self._cluster_by_boat_age(records)
            clusters.extend(age_clusters)

            # 4. Make/model clustering
            make_model_clusters = await self._cluster_by_make_model(records)
            clusters.extend(make_model_clusters)

            # 5. Geographic clustering
            geo_clusters = await self._cluster_by_geography(records)
            clusters.extend(geo_clusters)

            # 6. Feature-based clustering
            feature_clusters = await self._cluster_by_features(records)
            clusters.extend(feature_clusters)

            return clusters

        except Exception as e:
            logger.error(f"Advanced clustering failed: {e}")
            return []

    async def _detect_similarity_anomalies(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Detect anomalous similarity patterns"""
        anomalies = []

        try:
            # 1. Price anomalies
            price_anomalies = await self._detect_price_anomalies(records)
            anomalies.extend(price_anomalies)

            # 2. Specification anomalies
            spec_anomalies = await self._detect_specification_anomalies(records)
            anomalies.extend(spec_anomalies)

            # 3. Duplicate content anomalies
            content_anomalies = await self._detect_content_anomalies(records)
            anomalies.extend(content_anomalies)

            # 4. Source distribution anomalies
            source_anomalies = await self._detect_source_anomalies(records)
            anomalies.extend(source_anomalies)

            return anomalies

        except Exception as e:
            logger.error(f"Similarity anomaly detection failed: {e}")
            return []

    async def _generate_pattern_recommendations(
        self,
        statistical_patterns: Dict[str, Any],
        ml_insights: Dict[str, Any],
        similarity_clusters: List[Dict[str, Any]],
        anomaly_groups: List[Dict[str, Any]]
    ) -> List[Dict[str, Any]]:
        """Generate recommendations based on pattern analysis"""
        recommendations = []

        try:
            # Duplicate detection recommendations
            if ml_insights.get('text_similarity', {}).get('similar_text_pairs'):
                similar_pairs = ml_insights['text_similarity']['similar_text_pairs']
                if len(similar_pairs) > 10:
                    recommendations.append({
                        'type': 'duplicate_detection',
                        'priority': 'high',
                        'message': f"Found {len(similar_pairs)} highly similar text pairs - investigate for duplicates",
                        'action': 'review_similar_listings',
                        'data': similar_pairs[:10]
                    })

            # Price anomaly recommendations
            if anomaly_groups:
                price_anomalies = [a for a in anomaly_groups if a.get('type') == 'price_anomaly']
                if price_anomalies:
                    recommendations.append({
                        'type': 'price_validation',
                        'priority': 'medium',
                        'message': f"Found {len(price_anomalies)} price anomalies requiring review",
                        'action': 'validate_pricing',
                        'data': price_anomalies[:5]
                    })

            # Clustering recommendations
            if similarity_clusters:
                large_clusters = [c for c in similarity_clusters if len(c.get('items', [])) > 10]
                if large_clusters:
                    recommendations.append({
                        'type': 'data_quality',
                        'priority': 'low',
                        'message': f"Found {len(large_clusters)} large similarity clusters",
                        'action': 'review_data_patterns',
                        'data': large_clusters[:3]
                    })

            # Statistical pattern recommendations
            if statistical_patterns.get('make_frequency'):
                top_makes = list(statistical_patterns['make_frequency'].keys())[:3]
                recommendations.append({
                    'type': 'market_insight',
                    'priority': 'low',
                    'message': f"Most common boat makes: {', '.join(top_makes)}",
                    'action': 'market_analysis',
                    'data': statistical_patterns['make_frequency']
                })

            return recommendations

        except Exception as e:
            logger.error(f"Pattern recommendation generation failed: {e}")
            return []

    # Helper methods for advanced similarity analysis

    def _detect_price_outliers(self, prices: List[float]) -> List[Tuple[int, float]]:
        """Detect price outliers using statistical methods"""
        if len(prices) < 3:
            return []

        mean_price = statistics.mean(prices)
        std_dev = statistics.stdev(prices)

        outliers = []
        for i, price in enumerate(prices):
            z_score = abs((price - mean_price) / std_dev) if std_dev > 0 else 0
            if z_score > 2.5:  # More than 2.5 standard deviations
                outliers.append((i, price))

        return outliers

    def _cluster_prices(self, prices: List[float]) -> Dict[str, List[float]]:
        """Cluster prices into ranges"""
        clusters = {
            'budget': [],      # < 50k
            'mid_range': [],   # 50k - 200k
            'luxury': [],      # 200k - 500k
            'super_luxury': [] # > 500k
        }

        for price in prices:
            if price < 50000:
                clusters['budget'].append(price)
            elif price < 200000:
                clusters['mid_range'].append(price)
            elif price < 500000:
                clusters['luxury'].append(price)
            else:
                clusters['super_luxury'].append(price)

        return clusters

    def _cluster_by_decade(self, years: List[int]) -> Dict[str, List[int]]:
        """Cluster years by decade"""
        clusters = {}

        for year in years:
            decade = (year // 10) * 10
            decade_key = f"{decade}s"
            if decade_key not in clusters:
                clusters[decade_key] = []
            clusters[decade_key].append(year)

        return clusters

    def _categorize_boat_sizes(self, lengths: List[float]) -> Dict[str, List[float]]:
        """Categorize boats by size"""
        categories = {
            'small': [],       # < 30 ft
            'medium': [],      # 30-45 ft
            'large': [],       # 45-65 ft
            'very_large': []   # > 65 ft
        }

        for length in lengths:
            if length < 30:
                categories['small'].append(length)
            elif length < 45:
                categories['medium'].append(length)
            elif length < 65:
                categories['large'].append(length)
            else:
                categories['very_large'].append(length)

        return categories

    def _cluster_locations(self, locations: List[str]) -> Dict[str, List[str]]:
        """Cluster locations by region"""
        clusters = {}

        # Simple state-based clustering
        for location in locations:
            location_lower = location.lower()

            # Extract state abbreviations or names
            state = 'unknown'
            for abbrev, full_name in [
                ('fl', 'florida'), ('ca', 'california'), ('ny', 'new york'),
                ('tx', 'texas'), ('wa', 'washington'), ('ma', 'massachusetts')
            ]:
                if abbrev in location_lower or full_name in location_lower:
                    state = full_name
                    break

            if state not in clusters:
                clusters[state] = []
            clusters[state].append(location)

        return clusters

    def _calculate_correlation(self, data1: List[float], data2: List[float]) -> float:
        """Calculate Pearson correlation coefficient"""
        if len(data1) != len(data2) or len(data1) < 2:
            return 0.0

        n = len(data1)
        sum1 = sum(data1)
        sum2 = sum(data2)
        sum1_sq = sum(x * x for x in data1)
        sum2_sq = sum(x * x for x in data2)
        sum_products = sum(data1[i] * data2[i] for i in range(n))

        numerator = (n * sum_products) - (sum1 * sum2)
        denominator = ((n * sum1_sq - sum1 * sum1) * (n * sum2_sq - sum2 * sum2)) ** 0.5

        if denominator == 0:
            return 0.0

        return numerator / denominator

    def _identify_statistical_outliers(self, values: List[float]) -> List[Tuple[int, float]]:
        """Identify outliers using IQR method"""
        if len(values) < 4:
            return []

        sorted_values = sorted(values)
        n = len(sorted_values)

        q1_index = n // 4
        q3_index = 3 * n // 4

        q1 = sorted_values[q1_index]
        q3 = sorted_values[q3_index]
        iqr = q3 - q1

        lower_bound = q1 - 1.5 * iqr
        upper_bound = q3 + 1.5 * iqr

        outliers = []
        for i, value in enumerate(values):
            if value < lower_bound or value > upper_bound:
                outliers.append((i, value))

        return outliers

    def _group_similar_categorical_values(self, values: List[str]) -> Dict[str, List[str]]:
        """Group similar categorical values"""
        groups = {}

        # Simple grouping by first word or common prefixes
        for value in values:
            if not value:
                continue

            # Use first word as group key
            first_word = value.split()[0].lower()
            if first_word not in groups:
                groups[first_word] = []
            groups[first_word].append(value)

        # Filter groups with multiple items
        return {k: v for k, v in groups.items() if len(v) > 1}

    # Placeholder methods for complex clustering algorithms
    # These would be implemented with full ML libraries in production

    async def _calculate_weighted_euclidean_similarity(self, records: List[Dict[str, Any]]) -> List[List[float]]:
        """Calculate weighted Euclidean similarity matrix"""
        n = len(records)
        similarity_matrix = [[0.0 for _ in range(n)] for _ in range(n)]

        # Define important numeric fields with weights
        numeric_fields = {
            'price': 0.25,
            'year': 0.20,
            'length': 0.20,
            'beam': 0.10,
            'draft': 0.10,
            'displacement': 0.15
        }

        for i in range(n):
            for j in range(n):
                if i == j:
                    similarity_matrix[i][j] = 1.0
                else:
                    # Calculate weighted Euclidean distance
                    weighted_distances = []

                    for field, weight in numeric_fields.items():
                        val_i = records[i].get(field)
                        val_j = records[j].get(field)

                        # Skip if either value is missing
                        if val_i is None or val_j is None:
                            continue

                        # Convert to float
                        try:
                            val_i_float = float(val_i)
                            val_j_float = float(val_j)
                        except (ValueError, TypeError):
                            continue

                        # Normalize by the maximum value to get 0-1 range
                        max_val = max(abs(val_i_float), abs(val_j_float))
                        if max_val > 0:
                            normalized_distance = abs(val_i_float - val_j_float) / max_val
                            weighted_distances.append(normalized_distance * weight)

                    # Convert distance to similarity (1 - distance)
                    if weighted_distances:
                        total_distance = sum(weighted_distances)
                        total_weight = sum(numeric_fields.values())
                        normalized_distance = total_distance / total_weight if total_weight > 0 else 0.5
                        similarity = max(0.0, min(1.0, 1.0 - normalized_distance))
                    else:
                        # If no numeric fields to compare, use text similarity
                        text_i = str(records[i].get('make', '')) + str(records[i].get('model', ''))
                        text_j = str(records[j].get('make', '')) + str(records[j].get('model', ''))
                        if text_i and text_j:
                            # Simple character-level similarity
                            common_chars = sum(1 for a, b in zip(text_i.lower(), text_j.lower()) if a == b)
                            max_len = max(len(text_i), len(text_j))
                            similarity = common_chars / max_len if max_len > 0 else 0.0
                        else:
                            similarity = 0.3

                    similarity_matrix[i][j] = similarity

        return similarity_matrix

    async def _calculate_jaccard_similarity(self, records: List[Dict[str, Any]]) -> List[List[float]]:
        """Calculate Jaccard similarity matrix"""
        n = len(records)
        similarity_matrix = [[0.0 for _ in range(n)] for _ in range(n)]

        for i in range(n):
            for j in range(n):
                if i == j:
                    similarity_matrix[i][j] = 1.0
                else:
                    # Calculate Jaccard similarity based on field presence
                    set1 = set(k for k, v in records[i].items() if v)
                    set2 = set(k for k, v in records[j].items() if v)

                    if not set1 or not set2:
                        similarity = 0.0
                    else:
                        intersection = len(set1.intersection(set2))
                        union = len(set1.union(set2))
                        similarity = intersection / union if union > 0 else 0.0

                    similarity_matrix[i][j] = similarity

        return similarity_matrix

    async def _calculate_cosine_similarity(self, records: List[Dict[str, Any]]) -> List[List[float]]:
        """Calculate cosine similarity matrix"""
        n = len(records)
        similarity_matrix = [[0.0 for _ in range(n)] for _ in range(n)]

        # Simplified cosine similarity implementation
        for i in range(n):
            similarity_matrix[i][i] = 1.0
            for j in range(i + 1, n):
                # Simple text-based cosine similarity
                text1 = ' '.join(str(v) for v in records[i].values() if v)
                text2 = ' '.join(str(v) for v in records[j].values() if v)

                similarity = text_similarity(text1, text2)
                similarity_matrix[i][j] = similarity
                similarity_matrix[j][i] = similarity

        return similarity_matrix

    async def _calculate_boat_specific_similarity(self, records: List[Dict[str, Any]]) -> List[List[float]]:
        """Calculate boat-specific similarity scores"""
        from ..duplicate_detector import SimilarityMethod

        n = len(records)
        similarity_matrix = [[0.0 for _ in range(n)] for _ in range(n)]

        for i in range(n):
            similarity_matrix[i][i] = 1.0
            for j in range(i + 1, n):
                # Use existing boat-specific comparison logic
                result = await self._compare_records(records[i], records[j], SimilarityMethod.COMPOSITE)
                similarity = result.overall_similarity if result else 0.0

                similarity_matrix[i][j] = similarity
                similarity_matrix[j][i] = similarity

        return similarity_matrix

    # Additional clustering method implementations (simplified)

    async def _cluster_by_price_ranges(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by price ranges"""
        clusters = []
        price_ranges = [
            (0, 25000, 'budget'),
            (25000, 100000, 'mid_range'),
            (100000, 500000, 'luxury'),
            (500000, float('inf'), 'super_luxury')
        ]

        for min_price, max_price, category in price_ranges:
            cluster_items = []
            for i, record in enumerate(records):
                price = extract_numeric_value(record.get('price'))
                if price and min_price <= price < max_price:
                    cluster_items.append(i)

            if cluster_items:
                clusters.append({
                    'type': 'price_range',
                    'category': category,
                    'range': (min_price, max_price),
                    'items': cluster_items,
                    'size': len(cluster_items)
                })

        return clusters

    async def _cluster_by_boat_size(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by boat size"""
        clusters = []
        size_ranges = [
            (0, 30, 'small'),
            (30, 45, 'medium'),
            (45, 65, 'large'),
            (65, float('inf'), 'very_large')
        ]

        for min_length, max_length, category in size_ranges:
            cluster_items = []
            for i, record in enumerate(records):
                length = extract_numeric_value(record.get('length'))
                if length and min_length <= length < max_length:
                    cluster_items.append(i)

            if cluster_items:
                clusters.append({
                    'type': 'boat_size',
                    'category': category,
                    'range': (min_length, max_length),
                    'items': cluster_items,
                    'size': len(cluster_items)
                })

        return clusters

    async def _cluster_by_boat_age(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by boat age"""
        clusters = []
        current_year = datetime.now().year
        age_ranges = [
            (0, 5, 'new'),
            (5, 15, 'modern'),
            (15, 30, 'mature'),
            (30, float('inf'), 'vintage')
        ]

        for min_age, max_age, category in age_ranges:
            cluster_items = []
            for i, record in enumerate(records):
                year = extract_numeric_value(record.get('year'))
                if year:
                    age = current_year - year
                    if min_age <= age < max_age:
                        cluster_items.append(i)

            if cluster_items:
                clusters.append({
                    'type': 'boat_age',
                    'category': category,
                    'age_range': (min_age, max_age),
                    'items': cluster_items,
                    'size': len(cluster_items)
                })

        return clusters

    async def _cluster_by_make_model(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by make and model"""
        clusters = []
        make_model_groups = {}

        for i, record in enumerate(records):
            make = str(record.get('make', '')).lower().strip()
            model = str(record.get('model', '')).lower().strip()

            if make or model:
                key = f"{make}_{model}".strip('_')
                if key not in make_model_groups:
                    make_model_groups[key] = []
                make_model_groups[key].append(i)

        for key, items in make_model_groups.items():
            if len(items) > 1:  # Only clusters with multiple items
                make, model = key.split('_', 1) if '_' in key else (key, '')
                clusters.append({
                    'type': 'make_model',
                    'make': make,
                    'model': model,
                    'items': items,
                    'size': len(items)
                })

        return clusters

    async def _cluster_by_geography(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by geographic location"""
        clusters = []
        location_groups = {}

        for i, record in enumerate(records):
            location = str(record.get('location', '')).lower().strip()

            if location:
                # Extract state/region
                region = 'unknown'
                for state_abbrev, state_name in [
                    ('fl', 'florida'), ('ca', 'california'), ('ny', 'new_york'),
                    ('tx', 'texas'), ('wa', 'washington'), ('ma', 'massachusetts')
                ]:
                    if state_abbrev in location or state_name.replace('_', ' ') in location:
                        region = state_name
                        break

                if region not in location_groups:
                    location_groups[region] = []
                location_groups[region].append(i)

        for region, items in location_groups.items():
            if len(items) > 1:
                clusters.append({
                    'type': 'geography',
                    'region': region,
                    'items': items,
                    'size': len(items)
                })

        return clusters

    async def _cluster_by_features(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Cluster records by common features"""
        clusters = []

        # Extract common features
        all_features = set()
        for record in records:
            features = record.get('features', [])
            if isinstance(features, list):
                all_features.update(str(f).lower().strip() for f in features)
            elif isinstance(features, str):
                # Split by common delimiters
                feature_list = [f.strip().lower() for f in features.replace(',', ';').split(';')]
                all_features.update(feature_list)

        # Group records by significant features
        feature_groups = {}
        for feature in all_features:
            if len(feature) > 3:  # Filter short/meaningless features
                matching_records = []
                for i, record in enumerate(records):
                    record_features = record.get('features', [])
                    feature_text = str(record_features).lower()
                    if feature in feature_text:
                        matching_records.append(i)

                if len(matching_records) > 1:
                    feature_groups[feature] = matching_records

        # Create clusters for features with multiple records
        for feature, items in feature_groups.items():
            clusters.append({
                'type': 'feature',
                'feature': feature,
                'items': items,
                'size': len(items)
            })

        return clusters

    # Anomaly detection methods

    async def _detect_price_anomalies(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Detect price-related anomalies"""
        anomalies = []

        prices = []
        for record in records:
            price = extract_numeric_value(record.get('price'))
            if price:
                prices.append(price)

        if len(prices) > 2:
            outliers = self._identify_statistical_outliers(prices)
            for outlier_index, outlier_value in outliers:
                anomalies.append({
                    'type': 'price_anomaly',
                    'record_index': outlier_index,
                    'value': outlier_value,
                    'severity': 'high' if outlier_value > statistics.mean(prices) * 3 else 'medium'
                })

        return anomalies

    async def _detect_specification_anomalies(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Detect specification-related anomalies"""
        anomalies = []

        for i, record in enumerate(records):
            # Check for impossible combinations
            length = extract_numeric_value(record.get('length'))
            beam = extract_numeric_value(record.get('beam'))
            draft = extract_numeric_value(record.get('draft'))
            year = extract_numeric_value(record.get('year'))

            # Beam wider than length
            if length and beam and beam > length:
                anomalies.append({
                    'type': 'specification_anomaly',
                    'record_index': i,
                    'issue': 'beam_exceeds_length',
                    'values': {'length': length, 'beam': beam},
                    'severity': 'high'
                })

            # Draft deeper than reasonable for length
            if length and draft and draft > length * 0.3:
                anomalies.append({
                    'type': 'specification_anomaly',
                    'record_index': i,
                    'issue': 'excessive_draft',
                    'values': {'length': length, 'draft': draft},
                    'severity': 'medium'
                })

            # Future year
            current_year = datetime.now().year
            if year and year > current_year + 2:
                anomalies.append({
                    'type': 'specification_anomaly',
                    'record_index': i,
                    'issue': 'future_year',
                    'values': {'year': year},
                    'severity': 'high'
                })

        return anomalies

    async def _detect_content_anomalies(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Detect content-related anomalies"""
        anomalies = []

        # Detect suspiciously similar content
        for i in range(len(records)):
            for j in range(i + 1, len(records)):
                title1 = str(records[i].get('title', ''))
                title2 = str(records[j].get('title', ''))

                if title1 and title2:
                    similarity = text_similarity(title1, title2)
                    if similarity > 0.9:  # Very high similarity
                        anomalies.append({
                            'type': 'content_anomaly',
                            'record_indices': [i, j],
                            'issue': 'nearly_identical_titles',
                            'similarity': similarity,
                            'severity': 'medium'
                        })

        return anomalies

    async def _detect_source_anomalies(self, records: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Detect source distribution anomalies"""
        anomalies = []

        # Count records by source
        source_counts = {}
        for record in records:
            source_url = record.get('source_url', record.get('url', ''))
            if source_url:
                domain = extract_domain(source_url)
                source_counts[domain] = source_counts.get(domain, 0) + 1

        # Detect sources with unusual concentrations
        total_records = len(records)
        for domain, count in source_counts.items():
            concentration = count / total_records
            if concentration > 0.8:  # One source dominates
                anomalies.append({
                    'type': 'source_anomaly',
                    'domain': domain,
                    'count': count,
                    'concentration': concentration,
                    'issue': 'source_dominance',
                    'severity': 'medium'
                })

        return anomalies

    async def _cluster_by_numerical_similarity(self, records: List[Dict[str, Any]], numerical_data: Dict[str, List]) -> List[Dict[str, Any]]:
        """Cluster records by numerical similarity"""
        clusters = []

        # Simple k-means-like clustering for price ranges
        price_data = [x for x in numerical_data['price'] if x > 0]
        if len(price_data) > 3:
            # Define price clusters
            price_clusters = self._cluster_prices(price_data)

            for cluster_name, cluster_prices in price_clusters.items():
                if cluster_prices:
                    # Find record indices for this cluster
                    cluster_indices = []
                    for i, record in enumerate(records):
                        record_price = extract_numeric_value(record.get('price'))
                        if record_price in cluster_prices:
                            cluster_indices.append(i)

                    if cluster_indices:
                        clusters.append({
                            'type': 'numerical_similarity',
                            'feature': 'price',
                            'cluster_name': cluster_name,
                            'items': cluster_indices,
                            'size': len(cluster_indices)
                        })

        return clusters
