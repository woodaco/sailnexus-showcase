"""Recommendation-generator mixin for :class:`QualityAssessmentPipeline`.

Translates quality / validation / duplicate / pattern summaries into a
priority-ordered list of action recommendations for downstream consumers.
"""


class RecommendationsMixin:
    async def _generate_quality_recommendations(self, quality_summary):
        """Generate recommendations based on quality analysis"""

        recommendations = []

        if 'average_score' in quality_summary:
            avg_score = quality_summary['average_score']

            if avg_score < 60:
                recommendations.append({
                    'type': 'quality_improvement',
                    'priority': 'critical',
                    'title': 'Low Average Quality Score',
                    'message': f'Average quality score is {avg_score:.1f}%, indicating systemic quality issues',
                    'action': 'review_data_sources_and_extraction_processes',
                    'impact': 'high'
                })
            elif avg_score < 75:
                recommendations.append({
                    'type': 'quality_improvement',
                    'priority': 'medium',
                    'title': 'Moderate Quality Score',
                    'message': f'Average quality score is {avg_score:.1f}%, room for improvement',
                    'action': 'optimize_extraction_and_validation_rules',
                    'impact': 'medium'
                })

        # Grade distribution recommendations
        if 'grade_distribution' in quality_summary:
            distribution = quality_summary['grade_distribution']
            f_count = distribution.get('F', 0)
            total_count = sum(distribution.values())

            if total_count > 0 and f_count / total_count > 0.2:
                recommendations.append({
                    'type': 'quality_improvement',
                    'priority': 'high',
                    'title': 'High Failure Rate',
                    'message': f'{f_count} records ({f_count/total_count*100:.1f}%) have failing quality grades',
                    'action': 'investigate_and_fix_failing_records',
                    'impact': 'high'
                })

        return recommendations

    async def _generate_validation_recommendations(self, validation_summary):
        """Generate recommendations based on validation analysis"""

        recommendations = []

        if 'invalid_records' in validation_summary:
            invalid_count = validation_summary['invalid_records']
            total_count = validation_summary.get('total_records', 0)

            if total_count > 0 and invalid_count / total_count > 0.1:
                recommendations.append({
                    'type': 'validation_improvement',
                    'priority': 'high',
                    'title': 'High Validation Failure Rate',
                    'message': f'{invalid_count} records ({invalid_count/total_count*100:.1f}%) failed validation',
                    'action': 'review_and_improve_validation_rules',
                    'impact': 'medium'
                })

        # Most common issues recommendations
        if 'most_common_issues' in validation_summary:
            common_issues = validation_summary['most_common_issues']

            for issue, count in common_issues[:3]:
                recommendations.append({
                    'type': 'validation_improvement',
                    'priority': 'medium',
                    'title': f'Common Validation Issue: {issue}',
                    'message': f'Issue "{issue}" affects {count} records',
                    'action': f'address_validation_rule_{issue}',
                    'impact': 'low'
                })

        return recommendations

    async def _generate_duplicate_recommendations(self, duplicate_summary):
        """Generate recommendations based on duplicate analysis"""

        recommendations = []

        if 'duplicate_groups' in duplicate_summary:
            group_count = duplicate_summary['duplicate_groups']
            total_duplicates = duplicate_summary.get('total_duplicates', 0)

            if group_count > 0:
                recommendations.append({
                    'type': 'duplicate_management',
                    'priority': 'medium',
                    'title': 'Duplicate Records Detected',
                    'message': f'Found {group_count} duplicate groups affecting {total_duplicates} records',
                    'action': 'review_and_merge_duplicate_records',
                    'impact': 'medium'
                })

        return recommendations

    async def _generate_pattern_recommendations(self, pattern_analysis):
        """Generate recommendations based on pattern analysis"""

        recommendations = []

        # Add pattern-based recommendations based on analysis results
        if 'quality_patterns' in pattern_analysis:
            quality_patterns = pattern_analysis['quality_patterns']

            if 'score_distribution' in quality_patterns:
                distribution = quality_patterns['score_distribution']
                low_quality_count = distribution.get('low_quality_count', 0)

                if low_quality_count > 10:
                    recommendations.append({
                        'type': 'pattern_insight',
                        'priority': 'medium',
                        'title': 'Low Quality Pattern Detected',
                        'message': f'{low_quality_count} records show consistently low quality scores',
                        'action': 'investigate_common_quality_factors',
                        'impact': 'medium'
                    })

        return recommendations
