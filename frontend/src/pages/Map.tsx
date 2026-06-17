import { useEffect, useState, useCallback } from 'react';
import { Typography, Box, Paper, Chip, CircularProgress } from '@mui/material';
import { MapContainer, TileLayer, GeoJSON } from 'react-leaflet';
import type { GeoJsonObject } from 'geojson';
import type { Layer } from 'leaflet';
import { api } from '../services/api';
import 'leaflet/dist/leaflet.css';

interface RegionStat {
  regionId: string;
  regionName: string;
  totalWorkstations: number;
  onlineWorkstations: number;
  offlineWorkstations: number;
  totalIncidents: number;
}

interface GeoFeatureProperties {
  name?: string;
}

const regionNameMap: Record<string, string> = {
  'Brest': 'Брестская область',
  'Vitebsk': 'Витебская область',
  'Gomel': 'Гомельская область',
  'Grodno': 'Гродненская область',
  'Minsk': 'Минская область',
  'Mogilev': 'Могилёвская область',
  'City of Minsk': 'г. Минск',
};

function normalizeRegionName(geoName: string): string {
  return regionNameMap[geoName] ?? geoName;
}

// Approximate bounds of Belarus
const BELARUS_BOUNDS: [[number, number], [number, number]] = [
  [51.2, 23.2], // South-West
  [56.2, 32.8], // North-East
];

export default function Map() {
  const [geoData, setGeoData] = useState<GeoJsonObject | null>(null);
  const [stats, setStats] = useState<Record<string, RegionStat>>({});
  const [loading, setLoading] = useState(true);

  const fetchData = useCallback(async () => {
    try {
      setLoading(true);
      const [geoRes, statsRes] = await Promise.all([
        fetch('/belarus-regions.geojson').then((r) => r.json()),
        api.get<RegionStat[]>('/dashboard/regions'),
      ]);
      setGeoData(geoRes);
      const statsMap: Record<string, RegionStat> = {};
      statsRes.data.forEach((s) => {
        statsMap[s.regionName] = s;
      });
      setStats(statsMap);
    } catch (err) {
      console.error('Failed to load map data', err);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchData();
  }, [fetchData]);

  const getColor = (incidents: number) => {
    if (incidents === 0) return '#1b5e20';
    if (incidents <= 2) return '#fbc02d';
    if (incidents <= 5) return '#f57c00';
    return '#c62828';
  };

  const styleFeature = (feature?: { properties?: GeoFeatureProperties }) => {
    const geoName = feature?.properties?.name ?? '';
    const regionName = normalizeRegionName(geoName);
    const stat = stats[regionName];
    const incidents = stat?.totalIncidents ?? 0;
    return {
      fillColor: getColor(incidents),
      weight: 2,
      opacity: 1,
      color: '#ffffff',
      dashArray: '3',
      fillOpacity: 0.7,
    };
  };

  const onEachFeature = (feature: { properties?: GeoFeatureProperties }, layer: Layer) => {
    const geoName = feature?.properties?.name ?? '';
    const regionName = normalizeRegionName(geoName);
    const stat = stats[regionName];

    const popupContent = `
      <div style="font-family:sans-serif;min-width:200px">
        <h3 style="margin:0 0 8px 0">${regionName}</h3>
        <div style="display:flex;flex-direction:column;gap:4px">
          <div><strong>Рабочие станции:</strong> ${stat?.totalWorkstations ?? 0}</div>
          <div><strong>Онлайн:</strong> ${stat?.onlineWorkstations ?? 0}</div>
          <div><strong>Офлайн:</strong> ${stat?.offlineWorkstations ?? 0}</div>
          <div><strong>Инциденты:</strong> ${stat?.totalIncidents ?? 0}</div>
        </div>
      </div>
    `;
    layer.bindPopup(popupContent);
  };

  return (
    <Box>
      <Typography variant="h4" gutterBottom>
        Карта Беларуси
      </Typography>

      <Box sx={{ display: 'flex', gap: 1, mb: 2, flexWrap: 'wrap' }}>
        <Chip label="Нет инцидентов" sx={{ bgcolor: '#1b5e20', color: '#fff' }} />
        <Chip label="1–2 инцидента" sx={{ bgcolor: '#fbc02d', color: '#000' }} />
        <Chip label="3–5 инцидентов" sx={{ bgcolor: '#f57c00', color: '#fff' }} />
        <Chip label="6+ инцидентов" sx={{ bgcolor: '#c62828', color: '#fff' }} />
      </Box>

      <Paper sx={{ height: 600, overflow: 'hidden', position: 'relative' }}>
        {loading && (
          <Box
            sx={{
              position: 'absolute',
              inset: 0,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              zIndex: 1000,
              bgcolor: 'rgba(0,0,0,0.5)',
            }}
          >
            <CircularProgress />
          </Box>
        )}
        <MapContainer
          bounds={BELARUS_BOUNDS}
          minZoom={6}
          maxZoom={10}
          maxBounds={BELARUS_BOUNDS}
          maxBoundsViscosity={1.0}
          scrollWheelZoom={true}
          style={{ height: '100%', width: '100%' }}
        >
          <TileLayer
            attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
            url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png"
          />
          {geoData && (
            <GeoJSON
              data={geoData}
              style={styleFeature as any}
              onEachFeature={onEachFeature as any}
            />
          )}
        </MapContainer>
      </Paper>
    </Box>
  );
}
