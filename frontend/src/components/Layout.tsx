import { Outlet, useNavigate, Link, useLocation } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../store/hooks';
import { logoutAsync, logoutLocal } from '../store/authSlice';
import {
  Box,
  AppBar,
  Toolbar,
  Typography,
  Drawer,
  Tooltip,
  IconButton,
} from '@mui/material';
import DashboardIcon from '@mui/icons-material/Dashboard';
import ComputerIcon from '@mui/icons-material/Computer';
import UsbIcon from '@mui/icons-material/Usb';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import MapIcon from '@mui/icons-material/Map';
import LanIcon from '@mui/icons-material/Lan';
import ArticleIcon from '@mui/icons-material/Article';
import LogoutIcon from '@mui/icons-material/Logout';

const drawerWidth = 72;

const navItems = [
  { path: '/', icon: <DashboardIcon />, label: 'Панель' },
  { path: '/workstations', icon: <ComputerIcon />, label: 'Станции' },
  { path: '/devices', icon: <UsbIcon />, label: 'Устройства' },
  { path: '/incidents', icon: <WarningAmberIcon />, label: 'Инциденты' },
  { path: '/map', icon: <MapIcon />, label: 'Карта' },
  { path: '/remote-sessions', icon: <LanIcon />, label: 'Сессии' },
  { path: '/audit-logs', icon: <ArticleIcon />, label: 'Аудит' },
];

export default function Layout() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const location = useLocation();
  const { user } = useAppSelector((state) => state.auth);

  const handleLogout = async () => {
    try {
      await dispatch(logoutAsync()).unwrap();
    } catch {
      // ignore
    }
    dispatch(logoutLocal());
    navigate('/login');
  };

  return (
    <Box sx={{ display: 'flex', width: '100%' }}>
      <AppBar
        position="fixed"
        elevation={0}
        sx={{
          zIndex: (theme) => theme.zIndex.drawer + 1,
          backgroundColor: '#0a0b10',
          borderBottom: '1px solid rgba(148, 163, 184, 0.08)',
          width: { sm: `calc(100% - ${drawerWidth}px)` },
          ml: { sm: `${drawerWidth}px` },
        }}
      >
        <Toolbar sx={{ display: 'flex', justifyContent: 'space-between', minHeight: 60, px: 3 }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 600, letterSpacing: '-0.01em', color: '#f1f5f9' }}>
            OVD Monitor
          </Typography>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }}>
            {user && (
              <Typography variant="body2" color="text.secondary">
                {user.username}
              </Typography>
            )}
            <Tooltip title="Выйти">
              <IconButton onClick={handleLogout} size="small" sx={{ color: 'text.secondary', '&:hover': { color: 'error.main' } }}>
                <LogoutIcon fontSize="small" />
              </IconButton>
            </Tooltip>
          </Box>
        </Toolbar>
      </AppBar>

      <Drawer
        variant="permanent"
        sx={{
          width: drawerWidth,
          flexShrink: 0,
          '& .MuiDrawer-paper': {
            width: drawerWidth,
            boxSizing: 'border-box',
            backgroundColor: '#0a0b10',
            borderRight: '1px solid rgba(148, 163, 184, 0.08)',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            py: 1.5,
            gap: 0.5,
          },
        }}
      >
        <Box sx={{ mb: 3, mt: 1 }}>
          <Box
            sx={{
              width: 36,
              height: 36,
              borderRadius: 3,
              background: 'linear-gradient(135deg, #6366f1 0%, #2dd4bf 100%)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
            }}
          >
            <Typography sx={{ fontWeight: 700, color: '#fff', fontSize: '1rem' }}>O</Typography>
          </Box>
        </Box>

        {navItems.map((item) => {
          const active = location.pathname === item.path || location.pathname.startsWith(item.path + '/');
          return (
            <Tooltip title={item.label} placement="right" key={item.path}>
              <IconButton
                component={Link}
                to={item.path}
                sx={{
                  width: 44,
                  height: 44,
                  borderRadius: 3,
                  color: active ? '#f1f5f9' : '#64748b',
                  backgroundColor: active ? 'rgba(99, 102, 241, 0.12)' : 'transparent',
                  '&:hover': {
                    backgroundColor: active ? 'rgba(99, 102, 241, 0.18)' : 'rgba(148, 163, 184, 0.06)',
                    color: '#f1f5f9',
                  },
                  transition: 'all 0.2s ease',
                }}
              >
                {item.icon}
              </IconButton>
            </Tooltip>
          );
        })}
      </Drawer>

      <Box component="main" sx={{ flexGrow: 1, p: { xs: 2, md: 3 }, pt: 10, minHeight: '100vh' }}>
        <Outlet />
      </Box>
    </Box>
  );
}
