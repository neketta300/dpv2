import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Typography,
  Grid,
  Paper,
  Box,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Chip,
} from '@mui/material';
import ComputerIcon from '@mui/icons-material/Computer';
import ComputerOffIcon from '@mui/icons-material/ComputerTwoTone';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import UsbIcon from '@mui/icons-material/Usb';
import { api } from '../services/api';
import { getSignalRConnection } from '../services/signalr';

interface DashboardStats {
  totalWorkstations: number;
  onlineWorkstations: number;
  offlineWorkstations: number;
  totalIncidents: number;
  totalDevices: number;
  pendingDevices: number;
  approvedDevices: number;
  blockedDevices: number;
}

interface RegionStats {
  regionId: string;
  regionName: string;
  totalWorkstations: number;
  onlineWorkstations: number;
  offlineWorkstations: number;
  totalIncidents: number;
}

function StatCard({
  label,
  value,
  icon,
  accent,
  onClick,
}: {
  label: string;
  value: number;
  icon: React.ReactNode;
  accent: string;
  onClick?: () => void;
}) {
  return (
    <Paper
      onClick={onClick}
      sx={{
        p: 2.5,
        display: 'flex',
        alignItems: 'center',
        gap: 2.5,
        cursor: onClick ? 'pointer' : 'default',
        transition: 'all 0.2s ease',
        '&:hover': onClick
          ? { borderColor: `${accent}40`, transform: 'translateY(-2px)', boxShadow: 4 }
          : { borderColor: `${accent}40` },
      }}
    >
      <Box
        sx={{
          width: 44,
          height: 44,
          borderRadius: 3,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          backgroundColor: `${accent}12`,
          color: accent,
        }}
      >
        {icon}
      </Box>
      <Box>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 0.25 }}>
          {label}
        </Typography>
        <Typography variant="h4" sx={{ fontWeight: 700, letterSpacing: '-0.03em', lineHeight: 1.2 }}>
          {value}
        </Typography>
      </Box>
    </Paper>
  );
}

export default function Dashboard() {
  const navigate = useNavigate();
  const [stats, setStats] = useState<DashboardStats | null>(null);
  const [regionStats, setRegionStats] = useState<RegionStats[]>([]);
  const [, setLoading] = useState(true);
  const [, setSignalRStatus] = useState('Отключено');
  const [lastEvent, setLastEvent] = useState<string | null>(null);

  const fetchStats = async () => {
    try {
      const response = await api.get<DashboardStats>('/dashboard/stats');
      setStats(response.data);
    } catch (err) {
      console.error('Failed to fetch dashboard stats', err);
    } finally {
      setLoading(false);
    }
  };

  const fetchRegionStats = async () => {
    try {
      const response = await api.get<RegionStats[]>('/dashboard/regions');
      setRegionStats(response.data);
    } catch (err) {
      console.error('Failed to fetch region stats', err);
    }
  };

  useEffect(() => {
    fetchStats();
    fetchRegionStats();
    const interval = setInterval(() => {
      fetchStats();
      fetchRegionStats();
    }, 10000);
    return () => clearInterval(interval);
  }, []);

  useEffect(() => {
    const connection = getSignalRConnection();
    if (!connection) {
      setSignalRStatus('Нет подключения');
      return;
    }

    setSignalRStatus(connection.state);

    const onStatusChange = (workstationId: string, status: string) => {
      setLastEvent(`Рабочая станция ${workstationId} теперь ${status}`);
      fetchStats();
    };

    connection.on('WorkstationStatusChanged', onStatusChange);

    const interval = setInterval(() => {
      setSignalRStatus(getSignalRConnection()?.state || 'Отключено');
    }, 5000);

    return () => {
      connection.off('WorkstationStatusChanged', onStatusChange);
      clearInterval(interval);
    };
  }, []);

  return (
    <Box>
      <Box sx={{ mb: 4 }}>
        <Typography variant="h4" sx={{ mb: 0.5 }}>
          Панель управления
        </Typography>
        <Typography variant="h6" color="text.secondary" sx={{ mt: 0.5, fontWeight: 400 }}>
          Обзор состояния системы мониторинга
        </Typography>
      </Box>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <StatCard
            label="ПК онлайн"
            value={stats?.onlineWorkstations ?? 0}
            icon={<ComputerIcon />}
            accent="#10b981"
            onClick={() => navigate('/workstations?status=online')}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <StatCard
            label="ПК офлайн"
            value={stats?.offlineWorkstations ?? 0}
            icon={<ComputerOffIcon />}
            accent="#ef4444"
            onClick={() => navigate('/workstations?status=offline')}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <StatCard
            label="Инциденты"
            value={stats?.totalIncidents ?? 0}
            icon={<WarningAmberIcon />}
            accent="#f59e0b"
            onClick={() => navigate('/incidents')}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 6, lg: 3 }}>
          <StatCard
            label="USB-устройства"
            value={stats?.totalDevices ?? 0}
            icon={<UsbIcon />}
            accent="#6366f1"
            onClick={() => navigate('/devices')}
          />
        </Grid>
      </Grid>

      <Grid container spacing={2} sx={{ mt: 2 }}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Paper sx={{ p: 3 }}>
            <Typography variant="h6" sx={{ mb: 2.5, fontWeight: 600 }}>
              USB-устройства
            </Typography>
            <Grid container spacing={2}>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700, color: '#f59e0b' }}>
                    {stats?.pendingDevices ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    На рассмотрении
                  </Typography>
                </Box>
              </Grid>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700, color: '#10b981' }}>
                    {stats?.approvedDevices ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Одобрено
                  </Typography>
                </Box>
              </Grid>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700, color: '#ef4444' }}>
                    {stats?.blockedDevices ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Заблокировано
                  </Typography>
                </Box>
              </Grid>
            </Grid>
          </Paper>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Paper sx={{ p: 3 }}>
            <Typography variant="h6" sx={{ mb: 2.5, fontWeight: 600 }}>
              Рабочие станции
            </Typography>
            <Grid container spacing={2}>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700 }}>
                    {stats?.totalWorkstations ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Всего
                  </Typography>
                </Box>
              </Grid>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700, color: '#10b981' }}>
                    {stats?.onlineWorkstations ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Онлайн
                  </Typography>
                </Box>
              </Grid>
              <Grid size={{ xs: 4 }}>
                <Box sx={{ textAlign: 'center' }}>
                  <Typography variant="h4" sx={{ fontWeight: 700, color: '#ef4444' }}>
                    {stats?.offlineWorkstations ?? 0}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                    Офлайн
                  </Typography>
                </Box>
              </Grid>
            </Grid>
          </Paper>
        </Grid>
      </Grid>

      <Grid container spacing={2} sx={{ mt: 2 }}>
        <Grid size={{ xs: 12 }}>
          <Paper sx={{ p: 3 }}>
            <Typography variant="h6" sx={{ mb: 2.5, fontWeight: 600 }}>
              Станции по областям
            </Typography>
            <TableContainer>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Область</TableCell>
                    <TableCell align="center">Всего станций</TableCell>
                    <TableCell align="center">Онлайн</TableCell>
                    <TableCell align="center">Офлайн</TableCell>
                    <TableCell align="center">Инциденты</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {regionStats.map((r) => (
                    <TableRow key={r.regionId} hover>
                      <TableCell>
                        <Typography variant="body2" sx={{ fontWeight: 500 }}>
                          {r.regionName}
                        </Typography>
                      </TableCell>
                      <TableCell align="center">
                        <Typography variant="body2" sx={{ fontWeight: 600 }}>
                          {r.totalWorkstations}
                        </Typography>
                      </TableCell>
                      <TableCell align="center">
                        <Chip
                          label={r.onlineWorkstations}
                          size="small"
                          color="success"
                          variant="outlined"
                        />
                      </TableCell>
                      <TableCell align="center">
                        <Chip
                          label={r.offlineWorkstations}
                          size="small"
                          color="error"
                          variant="outlined"
                        />
                      </TableCell>
                      <TableCell align="center">
                        <Typography variant="body2" sx={{ fontWeight: 600 }}>
                          {r.totalIncidents}
                        </Typography>
                      </TableCell>
                    </TableRow>
                  ))}
                  {regionStats.length === 0 && (
                    <TableRow>
                      <TableCell colSpan={5} align="center" sx={{ py: 3 }}>
                        <Typography variant="body2" color="text.secondary">
                          Нет данных
                        </Typography>
                      </TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </TableContainer>
          </Paper>
        </Grid>
      </Grid>

      {lastEvent && (
        <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
          {lastEvent}
        </Typography>
      )}
    </Box>
  );
}
