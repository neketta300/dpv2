import { useEffect, useState } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import {
  Typography,
  Box,
  Chip,
  Card,
  CardContent,
  Grid,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  IconButton,
  Tooltip,
  Tabs,
  Tab,
  FormControl,
  InputLabel,
  Select,
  MenuItem,
} from '@mui/material';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import UsbIcon from '@mui/icons-material/Usb';
import WarningIcon from '@mui/icons-material/Warning';
import MemoryIcon from '@mui/icons-material/Memory';
import LanIcon from '@mui/icons-material/Lan';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import BlockIcon from '@mui/icons-material/Block';
import DeleteIcon from '@mui/icons-material/Delete';
import { api } from '../services/api';

interface WorkstationDetailData {
  workstation: {
    id: string;
    hostname: string;
    ipAddress: string;
    machineId: string;
    macAddress: string;
    status: string;
    lastSeen: string;
    agentVersion: string;
    createdAt: string;
    region: string | null;
    ovd: string | null;
  };
  devices: Array<{
    id: string;
    name: string;
    type: string;
    serialNumber: string;
    vendorId: string;
    productId: string;
    status: string;
    isConnected: boolean;
    createdAt: string;
    updatedAt: string | null;
  }>;
  incidents: Array<{
    id: string;
    type: string;
    severity: string;
    description: string;
    createdAt: string;
    resolvedAt: string | null;
  }>;
  processes: Array<{
    id: string;
    pid: number;
    name: string;
    path: string;
    user: string;
    startedAt: string;
  }>;
  networkInterfaces: Array<{
    name: string;
    type: string;
    macAddress: string;
    ipAddress: string;
    status: string;
    lastSeen: string;
  }>;
}

export default function WorkstationDetail() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [data, setData] = useState<WorkstationDetailData | null>(null);
  const [loading, setLoading] = useState(true);
  const [tab, setTab] = useState(0);
  const [deviceStatusFilter, setDeviceStatusFilter] = useState<string>('all');
  const [deviceConnectionFilter, setDeviceConnectionFilter] = useState<string>('all');

  useEffect(() => {
    if (!id) return;
    fetchDetails();
    const interval = setInterval(fetchDetails, 30000);
    return () => clearInterval(interval);
  }, [id]);

  const fetchDetails = async () => {
    try {
      setLoading(true);
      const response = await api.get<WorkstationDetailData>(`/workstations/${id}/details`);
      setData(response.data);
    } catch (err) {
      console.error('Failed to fetch workstation details', err);
    } finally {
      setLoading(false);
    }
  };

  const handleApproveDevice = async (deviceId: string) => {
    try {
      await api.post(`/devices/${deviceId}/approve`);
      fetchDetails();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка одобрения устройства');
    }
  };

  const handleBlockDevice = async (deviceId: string) => {
    try {
      await api.post(`/devices/${deviceId}/block`);
      fetchDetails();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка блокировки устройства');
    }
  };

  const handleDeleteDevice = async (deviceId: string, deviceName: string) => {
    if (!confirm(`Удалить устройство «${deviceName}»?`)) return;
    try {
      await api.delete(`/devices/${deviceId}`);
      fetchDetails();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка удаления устройства');
    }
  };

  const handleTabChange = (_event: React.SyntheticEvent, newValue: number) => {
    setTab(newValue);
  };

  const filteredDevices = data?.devices.filter((d) => {
    const statusMatch = deviceStatusFilter === 'all' || d.status === deviceStatusFilter;
    const connectionMatch =
      deviceConnectionFilter === 'all'
        ? true
        : deviceConnectionFilter === 'connected'
        ? d.isConnected
        : !d.isConnected;
    return statusMatch && connectionMatch;
  }) ?? [];

  const getStatusChip = (status: string) => {
    const color = status === 'online' ? 'success' : 'error';
    const label = status === 'online' ? 'Онлайн' : 'Офлайн';
    return <Chip label={label} color={color} size="small" variant="outlined" />;
  };

  const getConnectionChip = (isConnected: boolean) => (
    <Chip
      label={isConnected ? 'Подключено' : 'Отключено'}
      color={isConnected ? 'success' : 'default'}
      size="small"
      variant="outlined"
      sx={{ opacity: isConnected ? 1 : 0.6 }}
    />
  );

  const getDeviceStatusChip = (status: string) => {
    const colors: Record<string, 'default' | 'warning' | 'success' | 'error'> = {
      pending: 'warning',
      approved: 'success',
      blocked: 'error',
    };
    const labels: Record<string, string> = {
      pending: 'На рассмотрении',
      approved: 'Одобрено',
      blocked: 'Заблокировано',
    };
    return <Chip label={labels[status] || status} color={colors[status] || 'default'} size="small" variant="outlined" />;
  };

  const getSeverityChip = (severity: string) => {
    const colors: Record<string, 'default' | 'info' | 'warning' | 'error'> = {
      low: 'info',
      medium: 'warning',
      high: 'error',
      critical: 'error',
    };
    const labels: Record<string, string> = {
      low: 'Низкий',
      medium: 'Средний',
      high: 'Высокий',
      critical: 'Критический',
    };
    return <Chip label={labels[severity] || severity} color={colors[severity] || 'default'} size="small" variant="outlined" />;
  };

  if (loading && !data) {
    return (
      <Box>
        <Typography>Загрузка...</Typography>
      </Box>
    );
  }

  if (!data) {
    return (
      <Box>
        <Typography>Рабочая станция не найдена</Typography>
      </Box>
    );
  }

  const ws = data.workstation;

  return (
    <Box>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, mb: 4 }}>
        <Tooltip title="Назад">
          <IconButton onClick={() => navigate('/workstations')} sx={{ color: 'text.secondary' }}>
            <ArrowBackIcon />
          </IconButton>
        </Tooltip>
        <Typography variant="h4" sx={{ fontWeight: 600 }}>
          {ws.hostname}
        </Typography>
        {getStatusChip(ws.status)}
      </Box>

      <Grid container spacing={2} sx={{ mb: 3 }}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardContent sx={{ py: 2.5 }}>
              <Typography variant="h6" sx={{ mb: 2.5, fontWeight: 600 }}>Информация о станции</Typography>
              <Grid container spacing={1.5}>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">IP-адрес</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.ipAddress}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">MAC-адрес</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.macAddress}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">Machine ID</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography sx={{ wordBreak: 'break-all' }}>{ws.machineId}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">Область</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.region ?? '—'}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">ОВД</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.ovd ?? '—'}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">Версия агента</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.agentVersion || '—'}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">Последняя активность</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{ws.lastSeen ? new Date(ws.lastSeen).toLocaleString() : '—'}</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography color="text.secondary">Зарегистрирована</Typography></Grid>
                <Grid size={{ xs: 6 }}><Typography>{new Date(ws.createdAt).toLocaleString()}</Typography></Grid>
              </Grid>
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Card>
            <CardContent sx={{ py: 2.5 }}>
              <Typography variant="h6" sx={{ mb: 2.5, fontWeight: 600 }}>Сводка</Typography>
              <Grid container spacing={2}>
                <Grid size={{ xs: 6 }}>
                  <Box sx={{ textAlign: 'center', p: 1 }}>
                    <UsbIcon color="primary" sx={{ fontSize: 32 }} />
                    <Typography variant="h5">{data.devices.length}</Typography>
                    <Typography variant="body2" color="text.secondary">USB-устройств</Typography>
                  </Box>
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <Box sx={{ textAlign: 'center', p: 1 }}>
                    <WarningIcon color="warning" sx={{ fontSize: 32 }} />
                    <Typography variant="h5">{data.incidents.length}</Typography>
                    <Typography variant="body2" color="text.secondary">Инцидентов</Typography>
                  </Box>
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <Box sx={{ textAlign: 'center', p: 1 }}>
                    <MemoryIcon color="info" sx={{ fontSize: 32 }} />
                    <Typography variant="h5">{data.processes.length}</Typography>
                    <Typography variant="body2" color="text.secondary">Процессов</Typography>
                  </Box>
                </Grid>
                <Grid size={{ xs: 6 }}>
                  <Box sx={{ textAlign: 'center', p: 1 }}>
                    <LanIcon color="success" sx={{ fontSize: 32 }} />
                    <Typography variant="h5">{data.networkInterfaces.length}</Typography>
                    <Typography variant="body2" color="text.secondary">Сетевых интерфейсов</Typography>
                  </Box>
                </Grid>
              </Grid>
            </CardContent>
          </Card>
        </Grid>
      </Grid>

      <Paper sx={{ mb: 2 }}>
        <Tabs value={tab} onChange={handleTabChange}>
          <Tab label={`USB-устройства (${filteredDevices.length})`} />
          <Tab label={`Инциденты (${data.incidents.length})`} />
          <Tab label={`Процессы (${data.processes.length})`} />
          <Tab label={`Сеть (${data.networkInterfaces.length})`} />
        </Tabs>
      </Paper>

      {tab === 0 && (
        <Box sx={{ display: 'flex', gap: 2, mb: 2, flexWrap: 'wrap' }}>
          <FormControl size="small" sx={{ minWidth: 160 }}>
            <InputLabel>Статус</InputLabel>
            <Select
              value={deviceStatusFilter}
              label="Статус"
              onChange={(e) => setDeviceStatusFilter(e.target.value)}
            >
              <MenuItem value="all">Все статусы</MenuItem>
              <MenuItem value="pending">На рассмотрении</MenuItem>
              <MenuItem value="approved">Разрешено</MenuItem>
              <MenuItem value="blocked">Запрещено</MenuItem>
            </Select>
          </FormControl>
          <FormControl size="small" sx={{ minWidth: 160 }}>
            <InputLabel>Подключение</InputLabel>
            <Select
              value={deviceConnectionFilter}
              label="Подключение"
              onChange={(e) => setDeviceConnectionFilter(e.target.value)}
            >
              <MenuItem value="all">Все</MenuItem>
              <MenuItem value="connected">Подключено</MenuItem>
              <MenuItem value="disconnected">Отключено</MenuItem>
            </Select>
          </FormControl>
        </Box>
      )}

      {tab === 0 && (
        <TableContainer component={Paper} sx={{ overflowX: 'auto' }}>
          <Table size="small" sx={{ minWidth: 700 }}>
            <TableHead>
              <TableRow>
                <TableCell sx={{ minWidth: 140, maxWidth: 200 }}>Название</TableCell>
                <TableCell sx={{ width: 60 }}>VID</TableCell>
                <TableCell sx={{ width: 60 }}>PID</TableCell>
                <TableCell sx={{ minWidth: 100, maxWidth: 160 }}>Серийный номер</TableCell>
                <TableCell sx={{ width: 110 }}>Статус</TableCell>
                <TableCell sx={{ width: 110 }}>Подключение</TableCell>
                <TableCell sx={{ minWidth: 140 }}>Обнаружено</TableCell>
                <TableCell align="right" sx={{ width: 90 }}>Действия</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {filteredDevices.map((device) => (
                <TableRow key={device.id}>
                  <TableCell sx={{ maxWidth: 200, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={device.name}>{device.name}</TableCell>
                  <TableCell>{device.vendorId}</TableCell>
                  <TableCell>{device.productId}</TableCell>
                  <TableCell sx={{ maxWidth: 160, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={device.serialNumber}>{device.serialNumber}</TableCell>
                  <TableCell>{getDeviceStatusChip(device.status)}</TableCell>
                  <TableCell>{getConnectionChip(device.isConnected)}</TableCell>
                  <TableCell>{new Date(device.createdAt).toLocaleString()}</TableCell>
                  <TableCell align="right" sx={{ width: 90 }}>
                    <Box sx={{ display: 'flex', gap: 0.25, justifyContent: 'center' }}>
                      {device.status !== 'approved' && (
                        <Tooltip title="Одобрить">
                          <IconButton size="small" color="success" onClick={() => handleApproveDevice(device.id)} sx={{ p: 0.5 }}>
                            <CheckCircleIcon sx={{ fontSize: 18 }} />
                          </IconButton>
                        </Tooltip>
                      )}
                      {device.status !== 'blocked' && (
                        <Tooltip title="Заблокировать">
                          <IconButton size="small" color="error" onClick={() => handleBlockDevice(device.id)} sx={{ p: 0.5 }}>
                            <BlockIcon sx={{ fontSize: 18 }} />
                          </IconButton>
                        </Tooltip>
                      )}
                      <Tooltip title="Удалить устройство">
                        <IconButton size="small" color="default" onClick={() => handleDeleteDevice(device.id, device.name)} sx={{ p: 0.5 }}>
                          <DeleteIcon sx={{ fontSize: 18 }} />
                        </IconButton>
                      </Tooltip>
                    </Box>
                  </TableCell>
                </TableRow>
              ))}
              {filteredDevices.length === 0 && (
                <TableRow>
                  <TableCell colSpan={8} align="center">Нет USB-устройств по выбранным фильтрам</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      {tab === 1 && (
        <TableContainer component={Paper} sx={{ overflowX: 'auto' }}>
          <Table size="small" sx={{ minWidth: 600 }}>
            <TableHead>
              <TableRow>
                <TableCell sx={{ width: 80 }}>Тип</TableCell>
                <TableCell sx={{ width: 100 }}>Серьёзность</TableCell>
                <TableCell sx={{ minWidth: 200 }}>Описание</TableCell>
                <TableCell sx={{ minWidth: 140 }}>Создан</TableCell>
                <TableCell sx={{ width: 90 }}>Статус</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {data.incidents.map((incident) => (
                <TableRow key={incident.id}>
                  <TableCell>{incident.type}</TableCell>
                  <TableCell>{getSeverityChip(incident.severity)}</TableCell>
                  <TableCell sx={{ maxWidth: 300, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={incident.description}>{incident.description}</TableCell>
                  <TableCell>{new Date(incident.createdAt).toLocaleString()}</TableCell>
                  <TableCell>
                    {incident.resolvedAt ? (
                      <Chip label="Решён" color="success" size="small" variant="outlined" />
                    ) : (
                      <Chip label="Открыт" color="warning" size="small" variant="outlined" />
                    )}
                  </TableCell>
                </TableRow>
              ))}
              {data.incidents.length === 0 && (
                <TableRow>
                  <TableCell colSpan={5} align="center">Нет инцидентов</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      {tab === 2 && (
        <TableContainer component={Paper} sx={{ overflowX: 'auto' }}>
          <Table size="small" sx={{ minWidth: 600 }}>
            <TableHead>
              <TableRow>
                <TableCell sx={{ width: 60 }}>PID</TableCell>
                <TableCell sx={{ minWidth: 100 }}>Имя</TableCell>
                <TableCell sx={{ minWidth: 200 }}>Путь</TableCell>
                <TableCell sx={{ minWidth: 100 }}>Пользователь</TableCell>
                <TableCell sx={{ minWidth: 140 }}>Запущен</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {data.processes.map((proc) => (
                <TableRow key={proc.id}>
                  <TableCell>{proc.pid}</TableCell>
                  <TableCell>{proc.name}</TableCell>
                  <TableCell sx={{ maxWidth: 300, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{proc.path}</TableCell>
                  <TableCell>{proc.user}</TableCell>
                  <TableCell>{new Date(proc.startedAt).toLocaleString()}</TableCell>
                </TableRow>
              ))}
              {data.processes.length === 0 && (
                <TableRow>
                  <TableCell colSpan={5} align="center">Нет данных о процессах</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      {tab === 3 && (
        <TableContainer component={Paper} sx={{ overflowX: 'auto' }}>
          <Table size="small" sx={{ minWidth: 600 }}>
            <TableHead>
              <TableRow>
                <TableCell sx={{ minWidth: 120 }}>Имя</TableCell>
                <TableCell sx={{ width: 100 }}>Тип</TableCell>
                <TableCell sx={{ minWidth: 120 }}>MAC-адрес</TableCell>
                <TableCell sx={{ minWidth: 120 }}>IP-адрес</TableCell>
                <TableCell sx={{ width: 90 }}>Статус</TableCell>
                <TableCell sx={{ minWidth: 140 }}>Последняя активность</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {data.networkInterfaces.map((ni, idx) => (
                <TableRow key={idx}>
                  <TableCell>{ni.name}</TableCell>
                  <TableCell>{ni.type}</TableCell>
                  <TableCell>{ni.macAddress}</TableCell>
                  <TableCell>{ni.ipAddress}</TableCell>
                  <TableCell>{ni.status}</TableCell>
                  <TableCell>{new Date(ni.lastSeen).toLocaleString()}</TableCell>
                </TableRow>
              ))}
              {data.networkInterfaces.length === 0 && (
                <TableRow>
                  <TableCell colSpan={6} align="center">Нет данных о сетевых интерфейсах</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
      )}
    </Box>
  );
}
