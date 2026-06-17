import { useEffect, useState, useCallback } from 'react';
import {
  Typography,
  Box,
  Chip,
  TextField,
  FormControl,
  InputLabel,
  Select,
  MenuItem,
  IconButton,
  Tooltip,
  Button,
  Dialog,
  DialogTitle,
  DialogContent,
  DialogActions,
  type SelectChangeEvent,
} from '@mui/material';
import MonitorIcon from '@mui/icons-material/Monitor';
import PowerSettingsNewIcon from '@mui/icons-material/PowerSettingsNew';
import PlayArrowIcon from '@mui/icons-material/PlayArrow';
import InfoIcon from '@mui/icons-material/Info';
import EditIcon from '@mui/icons-material/Edit';
import DeleteIcon from '@mui/icons-material/Delete';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { DataGrid } from '@mui/x-data-grid';
import type { GridColDef, GridPaginationModel, GridSortModel } from '@mui/x-data-grid';
import { api } from '../services/api';

interface Workstation {
  id: string;
  hostname: string;
  ipAddress: string;
  machineId: string;
  macAddress: string;
  regionId: string | null;
  region: { name: string } | null;
  ovdId: string | null;
  ovd: { name: string } | null;
  rdpUsername: string | null;
  rdpPassword: string | null;
  status: string;
  lastSeen: string;
  agentVersion: string;
  createdAt: string;
}

interface Region {
  id: string;
  name: string;
}

interface Ovd {
  id: string;
  name: string;
  regionId: string;
}

export default function Workstations() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [rows, setRows] = useState<Workstation[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const initialStatus = searchParams.get('status') || 'all';
  const [statusFilter, setStatusFilter] = useState<string>(initialStatus);
  const [paginationModel, setPaginationModel] = useState<GridPaginationModel>({
    page: 0,
    pageSize: 10,
  });
  const [sortModel, setSortModel] = useState<GridSortModel>([
    { field: 'lastSeen', sort: 'desc' },
  ]);

  const [regions, setRegions] = useState<Region[]>([]);
  const [ovds, setOvds] = useState<Ovd[]>([]);
  const [editDialogOpen, setEditDialogOpen] = useState(false);
  const [editWorkstation, setEditWorkstation] = useState<Workstation | null>(null);
  const [editForm, setEditForm] = useState({
    hostname: '',
    ipAddress: '',
    macAddress: '',
    regionId: '',
    ovdId: '',
    rdpUsername: '',
    rdpPassword: '',
  });

  const fetchWorkstations = useCallback(async () => {
    try {
      setLoading(true);
      const response = await api.get<Workstation[]>('/workstations');
      setRows(response.data);
    } catch (err) {
      console.error('Failed to fetch workstations', err);
    } finally {
      setLoading(false);
    }
  }, []);

  const fetchRegions = useCallback(async () => {
    try {
      const response = await api.get<Region[]>('/regions');
      setRegions(response.data);
    } catch (err) {
      console.error('Failed to fetch regions', err);
    }
  }, []);

  const fetchOvds = useCallback(async () => {
    try {
      const response = await api.get<Ovd[]>('/ovds');
      setOvds(response.data);
    } catch (err) {
      console.error('Failed to fetch ovds', err);
    }
  }, []);

  useEffect(() => {
    fetchWorkstations();
    fetchRegions();
    fetchOvds();
    const interval = setInterval(fetchWorkstations, 30000);
    return () => clearInterval(interval);
  }, [fetchWorkstations, fetchRegions, fetchOvds]);

  const handleStatusChange = (event: SelectChangeEvent) => {
    setStatusFilter(event.target.value);
    setPaginationModel((prev) => ({ ...prev, page: 0 }));
  };

  const handleRemoteAccess = async (workstation: Workstation) => {
    try {
      const response = await api.post('/remotesessions', {
        workstationId: workstation.id,
      });
      const guacUrl = response.data.guacamoleUrl;
      window.open(guacUrl, '_blank');
    } catch (err) {
      console.error('Failed to start remote session', err);
    }
  };

  const handleShutdownAgent = async (workstation: Workstation) => {
    if (!confirm(`Отключить агента на рабочей станции «${workstation.hostname}»?`)) return;
    try {
      await api.post(`/workstations/${workstation.id}/shutdown-agent`);
      alert('Команда отключения агента отправлена');
      fetchWorkstations();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка отключения агента');
    }
  };

  const handleStartAgent = async (workstation: Workstation) => {
    if (!confirm(`Включить агента на рабочей станции «${workstation.hostname}» через Wake-on-LAN?`)) return;
    try {
      await api.post(`/workstations/${workstation.id}/start-agent`);
      alert('Команда включения агента отправлена (Wake-on-LAN)');
      fetchWorkstations();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка включения агента');
    }
  };

  const handleDelete = async (workstation: Workstation) => {
    if (!confirm(`Удалить рабочую станцию «${workstation.hostname}»? Это действие нельзя отменить.`)) return;
    try {
      await api.delete(`/workstations/${workstation.id}`);
      alert('Рабочая станция удалена');
      fetchWorkstations();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка удаления станции');
    }
  };

  const openEditDialog = (workstation: Workstation) => {
    setEditWorkstation(workstation);
    setEditForm({
      hostname: workstation.hostname,
      ipAddress: workstation.ipAddress,
      macAddress: workstation.macAddress,
      regionId: workstation.regionId ?? '',
      ovdId: workstation.ovdId ?? '',
      rdpUsername: workstation.rdpUsername ?? '',
      rdpPassword: workstation.rdpPassword ?? '',
    });
    setEditDialogOpen(true);
  };

  const handleEditSave = async () => {
    if (!editWorkstation) return;
    try {
      await api.put(`/workstations/${editWorkstation.id}`, {
        hostname: editForm.hostname,
        ipAddress: editForm.ipAddress,
        macAddress: editForm.macAddress,
        regionId: editForm.regionId || null,
        ovdId: editForm.ovdId || null,
      });
      // Update RDP credentials separately
      if (editForm.rdpUsername !== (editWorkstation.rdpUsername ?? '') ||
          editForm.rdpPassword !== (editWorkstation.rdpPassword ?? '')) {
        await api.patch(`/workstations/${editWorkstation.id}/rdp-credentials`, {
          rdpUsername: editForm.rdpUsername || null,
          rdpPassword: editForm.rdpPassword || null,
        });
      }
      alert('Рабочая станция обновлена');
      setEditDialogOpen(false);
      fetchWorkstations();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка обновления станции');
    }
  };

  const isOnline = (row: Workstation) => {
    return row.status !== 'offline' && new Date(row.lastSeen).getTime() > Date.now() - 2 * 60 * 1000;
  };

  const filteredRows = rows.filter((row) => {
    const matchesSearch =
      search === '' ||
      row.hostname.toLowerCase().includes(search.toLowerCase()) ||
      row.ipAddress.includes(search) ||
      row.macAddress.toLowerCase().includes(search.toLowerCase());

    const online = isOnline(row);
    const matchesStatus =
      statusFilter === 'all' ||
      (statusFilter === 'online' && online) ||
      (statusFilter === 'offline' && !online);

    return matchesSearch && matchesStatus;
  });

  const columns: GridColDef<Workstation>[] = [
    {
      field: 'hostname',
      headerName: 'Имя хоста',
      flex: 1,
      minWidth: 150,
      renderCell: (params) => (
        <Box
          sx={{ cursor: 'pointer', color: 'primary.main', '&:hover': { textDecoration: 'underline' } }}
          onClick={() => navigate(`/workstations/${params.row.id}`)}
        >
          {params.value}
        </Box>
      ),
    },
    {
      field: 'ipAddress',
      headerName: 'IP-адрес',
      width: 140,
    },
    {
      field: 'macAddress',
      headerName: 'MAC-адрес',
      width: 130,
    },
    {
      field: 'status',
      headerName: 'Статус',
      width: 110,
      renderCell: (params) => {
        const online = isOnline(params.row);
        return (
          <Chip
            label={online ? 'Онлайн' : 'Офлайн'}
            color={online ? 'success' : 'error'}
            size="small"
            variant="outlined"
          />
        );
      },
    },
    {
      field: 'region',
      headerName: 'Область',
      width: 120,
      valueGetter: (_value, row) => row.region?.name ?? '—',
    },
    {
      field: 'ovd',
      headerName: 'ОВД',
      width: 120,
      valueGetter: (_value, row) => row.ovd?.name ?? '—',
    },
    {
      field: 'lastSeen',
      headerName: 'Последняя активность',
      width: 160,
      valueFormatter: (value: string) => {
        if (!value) return '—';
        return new Date(value).toLocaleString();
      },
    },
    {
      field: 'agentVersion',
      headerName: 'Агент',
      width: 100,
    },
    {
      field: 'actions',
      headerName: 'Действия',
      width: 160,
      sortable: false,
      filterable: false,
      renderCell: (params) => {
        const online = isOnline(params.row);
        return (
          <Box sx={{ display: 'flex', gap: 0, justifyContent: 'center', alignItems: 'center', width: '100%', height: '100%' }}>
            <Tooltip title="Удалённый доступ">
              <IconButton color="primary" size="small" onClick={() => handleRemoteAccess(params.row)} sx={{ p: 0.5 }}>
                <MonitorIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
            {!online && (
              <Tooltip title="Включить агента (Wake-on-LAN)">
                <IconButton color="success" size="small" onClick={() => handleStartAgent(params.row)} sx={{ p: 0.5 }}>
                  <PlayArrowIcon sx={{ fontSize: 18 }} />
                </IconButton>
              </Tooltip>
            )}
            {online && (
              <Tooltip title="Отключить агента">
                <IconButton color="error" size="small" onClick={() => handleShutdownAgent(params.row)} sx={{ p: 0.5 }}>
                  <PowerSettingsNewIcon sx={{ fontSize: 18 }} />
                </IconButton>
              </Tooltip>
            )}
            <Box sx={{ width: 1, height: 16, bgcolor: 'divider', mx: 0.25 }} />
            <Tooltip title="Редактировать">
              <IconButton color="info" size="small" onClick={() => openEditDialog(params.row)} sx={{ p: 0.5 }}>
                <EditIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
            <Tooltip title="Подробная информация">
              <IconButton color="primary" size="small" onClick={() => navigate(`/workstations/${params.row.id}`)} sx={{ p: 0.5 }}>
                <InfoIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
            <Tooltip title="Удалить станцию">
              <IconButton color="error" size="small" onClick={() => handleDelete(params.row)} sx={{ p: 0.5 }}>
                <DeleteIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
          </Box>
        );
      },
    },
  ];

  return (
    <Box>
      <Box sx={{ mb: 4 }}>
        <Typography variant="h4" sx={{ mb: 0.5 }}>
          Рабочие станции
        </Typography>
        <Typography variant="body2" color="text.secondary">
          Управление агентами и удалённый доступ
        </Typography>
      </Box>

      <Box sx={{ display: 'flex', gap: 2, mb: 3, flexWrap: 'wrap' }}>
        <TextField
          placeholder="Поиск по имени, IP или MAC..."
          size="small"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPaginationModel((prev) => ({ ...prev, page: 0 }));
          }}
          sx={{ minWidth: 280 }}
        />
        <FormControl size="small" sx={{ minWidth: 140 }}>
          <InputLabel>Статус</InputLabel>
          <Select value={statusFilter} label="Статус" onChange={handleStatusChange}>
            <MenuItem value="all">Все</MenuItem>
            <MenuItem value="online">Онлайн</MenuItem>
            <MenuItem value="offline">Офлайн</MenuItem>
          </Select>
        </FormControl>
      </Box>

      <DataGrid
        rows={filteredRows}
        columns={columns}
        loading={loading}
        paginationModel={paginationModel}
        onPaginationModelChange={setPaginationModel}
        pageSizeOptions={[5, 10, 25, 50]}
        sortModel={sortModel}
        onSortModelChange={setSortModel}
        disableRowSelectionOnClick
        density="comfortable"
        sx={{ border: 'none' }}
      />

      <Dialog open={editDialogOpen} onClose={() => setEditDialogOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle>Редактирование рабочей станции</DialogTitle>
        <DialogContent>
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2, mt: 1 }}>
            <TextField
              label="Имя хоста"
              value={editForm.hostname}
              onChange={(e) => setEditForm({ ...editForm, hostname: e.target.value })}
              fullWidth
              size="small"
            />
            <TextField
              label="IP-адрес"
              value={editForm.ipAddress}
              onChange={(e) => setEditForm({ ...editForm, ipAddress: e.target.value })}
              fullWidth
              size="small"
            />
            <TextField
              label="MAC-адрес"
              value={editForm.macAddress}
              onChange={(e) => setEditForm({ ...editForm, macAddress: e.target.value })}
              fullWidth
              size="small"
              helperText="Формат: AA-BB-CC-DD-EE-FF"
            />
            <FormControl fullWidth size="small">
              <InputLabel>Область</InputLabel>
              <Select
                value={editForm.regionId}
                label="Область"
                onChange={(e) => setEditForm({ ...editForm, regionId: e.target.value })}
              >
                <MenuItem value=""><em>Не выбрано</em></MenuItem>
                {regions.map((r) => (
                  <MenuItem key={r.id} value={r.id}>{r.name}</MenuItem>
                ))}
              </Select>
            </FormControl>
            <FormControl fullWidth size="small">
              <InputLabel>ОВД</InputLabel>
              <Select
                value={editForm.ovdId}
                label="ОВД"
                onChange={(e) => setEditForm({ ...editForm, ovdId: e.target.value })}
              >
                <MenuItem value=""><em>Не выбрано</em></MenuItem>
                {ovds
                  .filter((o) => !editForm.regionId || o.regionId === editForm.regionId)
                  .map((o) => (
                    <MenuItem key={o.id} value={o.id}>{o.name}</MenuItem>
                  ))}
              </Select>
            </FormControl>
            <Typography variant="subtitle2" sx={{ mt: 1 }}>
              Учётные данные RDP
            </Typography>
            <TextField
              label="Имя пользователя RDP"
              value={editForm.rdpUsername}
              onChange={(e) => setEditForm({ ...editForm, rdpUsername: e.target.value })}
              fullWidth
              size="small"
              helperText="Если не указано, используются глобальные настройки"
            />
            <TextField
              label="Пароль RDP"
              value={editForm.rdpPassword}
              onChange={(e) => setEditForm({ ...editForm, rdpPassword: e.target.value })}
              fullWidth
              size="small"
              type="password"
              helperText="Если не указано, используются глобальные настройки"
            />
          </Box>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setEditDialogOpen(false)}>Отмена</Button>
          <Button variant="contained" onClick={handleEditSave}>Сохранить</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
